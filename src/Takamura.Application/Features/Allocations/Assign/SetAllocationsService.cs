using FluentResults;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Features.Balances;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Features.Categories;
using Takamura.Application.Features.Months;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.Allocations.Assign;

/// <summary>One envelope's amount for the month: 0 removes its allocation. <see cref="RowVersion"/> names the allocation it replaces (C10).</summary>
public sealed record AllocationItem(int? SubCategoryId, decimal? Amount, string? Description, string? RowVersion);

public sealed record SetAllocationsInput(int BudgetId, int? Year, int? Month, IReadOnlyList<AllocationItem>? Allocations);

/// <summary>An item as saved; a removed one has no id and no version.</summary>
public sealed record AssignedAllocation(int? Id, int SubCategoryId, decimal Amount, string? Description, AllocationType Type, string? RowVersion);

public sealed record AssignedMonth(string Currency, int Year, int Month, IReadOnlyList<AssignedAllocation> Allocations, decimal LeftToAssign, IReadOnlyList<string> Warnings);

/// <summary>
/// UC-019: sets the amount of each listed envelope in one month, all or none (C9). An open month assigns at most its budget;
/// a closed one only reassigns, keeping its total (C15, DEC-020). Lowering an envelope below what it spent warns (C11).
/// </summary>
public sealed class SetAllocationsService(TakamuraDbContext db, BudgetAccess access, BalanceCalculator balances)
{
    public const int MaxItems = 100;

    public async Task<Result<AssignedMonth>> Handle(SetAllocationsInput input, CancellationToken cancellationToken)
    {
        var request = Validate(input);
        if (request.IsFailed)
        {
            return request.ToResult();
        }

        var allowed = await access.CanWrite(input.BudgetId, cancellationToken);
        return allowed.IsFailed ? allowed : await Assign(input.BudgetId, request.Value, cancellationToken);
    }

    private static Result<Request> Validate(SetAllocationsInput input)
    {
        var month = YearMonth.Create(input.Year ?? 0, input.Month ?? 0);
        var items = input.Allocations ?? [];
        var errors = month.Errors.Select(e => e.Message).ToList();
        errors.AddRange(items.Count switch
        {
            0 => ["At least 1 allocation is required"],
            > MaxItems => [$"At most {MaxItems} allocations can be sent at once"],
            _ => items.SelectMany((item, index) => Errors(item, $" on item {index + 1}")),
        });
        return errors.Count > 0
            ? Result.Fail(errors)
            : new Request(month.Value, [.. items.Select(i => new Line(i.SubCategoryId!.Value, i.Amount!.Value, Description(i.Description), i.RowVersion))]);
    }

    private static IEnumerable<string> Errors(AllocationItem item, string where)
    {
        var id = item.SubCategoryId is null ? [$"SubCategory id is required{where}"] : Array.Empty<string>();
        var amount = Money.Amount(item.Amount, a => a >= 0, "must not be negative", where).Errors.Select(e => e.Message);
        var description = Description(item.Description)?.Length > Text.MaxLength ? [$"Description must be at most {Text.MaxLength} characters{where}"] : Array.Empty<string>();
        return id.Concat(amount).Concat(description);
    }

    private static string? Description(string? description) => string.IsNullOrWhiteSpace(description) ? null : description.Trim();

    private async Task<Result<AssignedMonth>> Assign(int budgetId, Request request, CancellationToken cancellationToken)
    {
        var envelopes = await Envelopes(budgetId, request, cancellationToken);
        if (envelopes.IsFailed)
        {
            return envelopes.ToResult();
        }

        await using var transaction = await db.BeginBudgetWrite(budgetId, cancellationToken);
        var month = request.Month;
        var existing = await db.Allocations
            .Where(a => a.BudgetId == budgetId && a.Year == month.Year && a.Month == month.Month)
            .ToDictionaryAsync(a => a.SubCategoryId, cancellationToken);
        var checks = await Check(budgetId, request, envelopes.Value, existing, cancellationToken);
        if (checks.IsFailed)
        {
            return checks.ToResult();
        }

        var warnings = await Warnings(budgetId, request, envelopes.Value, existing, cancellationToken);
        var saved = request.Lines.Select(line => Apply(budgetId, month, line, existing.GetValueOrDefault(line.SubCategoryId))).ToList();
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        var allocations = request.Lines.Zip(saved, (line, allocation) => Output(line, allocation, envelopes.Value[line.SubCategoryId].Type)).ToList();
        return new AssignedMonth("USD", month.Year, month.Month, allocations, checks.Value, warnings);
    }

    // Every subcategory once and in this budget (C1: an id in the body that is not found is a 400).
    private async Task<Result<Dictionary<int, Envelope>>> Envelopes(int budgetId, Request request, CancellationToken cancellationToken)
    {
        var ids = request.Lines.Select(l => l.SubCategoryId).Distinct().ToList();
        var envelopes = await db.SubCategories
            .Where(s => ids.Contains(s.Id) && s.Category.BudgetId == budgetId)
            .ToDictionaryAsync(s => s.Id, s => new Envelope(s.Description, s.Type, s.IsArchived), cancellationToken);
        var missing = request.Lines.Select((line, index) => (line, index)).Where(l => !envelopes.ContainsKey(l.line.SubCategoryId))
            .Select(l => $"SubCategory does not exist on item {l.index + 1}");
        var twice = request.Lines.GroupBy(l => l.SubCategoryId).Where(g => g.Count() > 1 && envelopes.ContainsKey(g.Key))
            .Select(g => $"SubCategory {envelopes[g.Key].Name} appears more than once");
        var errors = missing.Concat(twice).ToList();
        return errors.Count > 0 ? Result.Fail(errors) : envelopes;
    }

    // Versions (C10), archived envelopes (C12), then the month's total: answers LeftToAssign(m) after the change.
    private async Task<Result<decimal>> Check(
        int budgetId, Request request, Dictionary<int, Envelope> envelopes, Dictionary<int, Allocation> existing, CancellationToken cancellationToken)
    {
        foreach (var line in request.Lines)
        {
            var allowed = Check(line, envelopes[line.SubCategoryId], existing.GetValueOrDefault(line.SubCategoryId));
            if (allowed.IsFailed)
            {
                return allowed;
            }
        }

        var month = request.Month;
        var monthBudget = await db.MonthBudgets.AsNoTracking()
            .SingleOrDefaultAsync(m => m.BudgetId == budgetId && m.Year == month.Year && m.Month == month.Month, cancellationToken);
        if (monthBudget is null)
        {
            return Result.Fail($"Set the budget for {month} before assigning money");
        }

        var total = existing.Values.Where(a => request.Lines.All(l => l.SubCategoryId != a.SubCategoryId)).Sum(a => a.Amount) + request.Lines.Sum(l => l.Amount);
        return Total(monthBudget, total).Bind(() => Result.Ok(monthBudget.Amount - total));
    }

    private static Result Check(Line line, Envelope envelope, Allocation? existing) => existing switch
    {
        null when line.RowVersion is not null => Result.Fail(new PreconditionFailedError(AllocationMessages.Changed(envelope.Name))),
        null when envelope.IsArchived && line.Amount > 0 => Result.Fail($"SubCategory {envelope.Name} is archived"),
        null => Result.Ok(),
        _ => RowVersions.Check(existing.RowVersion, line.RowVersion, AllocationMessages.Changed(envelope.Name)),
    };

    private static Result Total(MonthBudget monthBudget, decimal total)
    {
        if (monthBudget.State == MonthBudgetState.Closed && total != monthBudget.Amount)
        {
            return Result.Fail($"{monthBudget.Period} is closed: assignments must still add up to {Money.Format(monthBudget.Amount)} (now {Money.Format(total)})");
        }

        return total > monthBudget.Amount
            ? Result.Fail($"Assignments for {monthBudget.Period} would exceed the month budget by {Money.Format(total - monthBudget.Amount)}")
            : Result.Ok();
    }

    // C11, UC-033: a lowered envelope whose Available(s, m) goes negative.
    private async Task<List<string>> Warnings(
        int budgetId, Request request, Dictionary<int, Envelope> envelopes, Dictionary<int, Allocation> existing, CancellationToken cancellationToken)
    {
        var lowered = request.Lines.Where(l => l.Amount < (existing.GetValueOrDefault(l.SubCategoryId)?.Amount ?? 0)).ToList();
        if (lowered.Count == 0)
        {
            return [];
        }

        var ledger = await balances.Envelopes(budgetId, request.Month, cancellationToken);
        return [.. lowered
            .Select(l => (Envelope: envelopes[l.SubCategoryId], ledger.WithAssigned(l.SubCategoryId, request.Month, l.Amount).Month(l.SubCategoryId, request.Month).Available))
            .Where(e => e.Available < 0)
            .Select(e => $"{e.Envelope.Name} will be overspent by {Money.Format(-e.Available)} in {request.Month}")];
    }

    private Allocation? Apply(int budgetId, YearMonth month, Line line, Allocation? existing)
    {
        if (line.Amount == 0)
        {
            if (existing is not null)
            {
                db.Allocations.Remove(existing);
            }

            return null;
        }

        var allocation = existing ?? db.Allocations.Add(Allocation.Create(budgetId, line.SubCategoryId, month, line.Amount, line.Description)).Entity;
        allocation.Change(line.Amount, line.Description);
        return allocation;
    }

    private static AssignedAllocation Output(Line line, Allocation? allocation, SubCategoryType type) => allocation is null
        ? new AssignedAllocation(null, line.SubCategoryId, 0, null, Allocation.TypeOf(type), null)
        : new AssignedAllocation(allocation.Id, line.SubCategoryId, allocation.Amount, allocation.Description, Allocation.TypeOf(type), RowVersions.Format(allocation.RowVersion));

    private sealed record Request(YearMonth Month, IReadOnlyList<Line> Lines);

    private sealed record Line(int SubCategoryId, decimal Amount, string? Description, string? RowVersion);

    private sealed record Envelope(string Name, SubCategoryType Type, bool IsArchived);
}
