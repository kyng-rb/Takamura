using FluentResults;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Features.Balances;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Features.Categories;
using Takamura.Application.Features.Months;
using Takamura.Application.Features.SinkingFunds;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.Allocations.Copy;

/// <summary>How a sinking fund is copied: its suggested contribution for the target month (the default), or the source amount.</summary>
public enum FundCopy
{
    Copy,
    Suggested,
}

public enum SkipReason
{
    Archived,
    AlreadyAllocated,
    FundCovered,
}

public sealed record CopyAllocationsInput(int BudgetId, int? FromYear, int? FromMonth, int? ToYear, int? ToMonth, string? SinkingFunds);

public sealed record CopiedAllocation(int Id, int SubCategoryId, decimal Amount, string? Description, string RowVersion);

public sealed record SkippedAllocation(int SubCategoryId, SkipReason Reason);

public sealed record CopiedAllocations(IReadOnlyList<CopiedAllocation> Created, IReadOnlyList<SkippedAllocation> Skipped, decimal MonthBudget, decimal LeftToAssign);

/// <summary>
/// UC-023: a month's allocations copied into a later month in one transaction (C9), never over what the target already has, so
/// running it twice creates nothing the second time. The target's month budget is created for the total (UC-042) or must fit it (UC-019).
/// </summary>
public sealed class CopyAllocationsService(TakamuraDbContext db, BudgetAccess access, BalanceCalculator balances)
{
    public async Task<Result<CopiedAllocations>> Handle(CopyAllocationsInput input, CancellationToken cancellationToken)
    {
        var request = Validate(input);
        var allowed = request.IsFailed ? request.ToResult() : await access.CanWrite(input.BudgetId, cancellationToken);
        return allowed.IsFailed ? allowed : await Copy(input.BudgetId, request.Value, cancellationToken);
    }

    private static Result<Request> Validate(CopyAllocationsInput input)
    {
        var from = YearMonth.Create(input.FromYear ?? 0, input.FromMonth ?? 0, "From");
        var to = YearMonth.Create(input.ToYear ?? 0, input.ToMonth ?? 0, "To");
        var funds = input.SinkingFunds is null ? FundCopy.Suggested : EnumNames.Parse<FundCopy>(input.SinkingFunds, "Sinking funds");
        var valid = Result.Merge(from.ToResult(), to.ToResult(), funds.ToResult());
        if (valid.IsFailed)
        {
            return valid;
        }

        return to.Value > from.Value ? new Request(from.Value, to.Value, funds.Value) : Result.Fail("Target month must be after the source month");
    }

    private async Task<Result<CopiedAllocations>> Copy(int budgetId, Request request, CancellationToken cancellationToken)
    {
        await using var transaction = await db.BeginBudgetWrite(budgetId, cancellationToken);
        var target = await db.MonthBudgets.SingleOrDefaultAsync(m => m.BudgetId == budgetId && m.Year == request.To.Year && m.Month == request.To.Month, cancellationToken);
        var sources = await Sources(budgetId, request.From, cancellationToken);
        var refused = Refusal(request, sources, target);
        if (refused.IsFailed)
        {
            return refused;
        }

        var plan = await Plan(budgetId, request, sources, cancellationToken);
        var room = await Room(budgetId, request.To, target, plan.Lines.Sum(l => l.Amount), cancellationToken);
        if (room.IsFailed)
        {
            return room.ToResult();
        }

        var created = plan.Lines.Select(l => db.Allocations.Add(Allocation.Create(budgetId, l.SubCategoryId, request.To, l.Amount, l.Description)).Entity).ToList();
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        var output = created.Select(a => new CopiedAllocation(a.Id, a.SubCategoryId, a.Amount, a.Description, RowVersions.Format(a.RowVersion))).ToList();
        return new CopiedAllocations(output, plan.Skipped, room.Value.MonthBudget, room.Value.LeftToAssign);
    }

    private static Result Refusal(Request request, List<Source> sources, MonthBudget? target)
    {
        if (sources.Count == 0)
        {
            return Result.Fail($"There are no allocations in {request.From} to copy");
        }

        // Copying changes a month's total, which a closed month keeps (C15): reopen it first (UC-043).
        return target?.EnsureOpen() ?? Result.Ok();
    }

    // In tree order (UC-010).
    private Task<List<Source>> Sources(int budgetId, YearMonth from, CancellationToken cancellationToken) =>
        db.Allocations.AsNoTracking()
            .Where(a => a.BudgetId == budgetId && a.Year == from.Year && a.Month == from.Month)
            .OrderBy(a => a.SubCategory.Category.SortOrder).ThenBy(a => a.SubCategory.SortOrder)
            .Select(a => new Source(a.SubCategoryId, a.Amount, a.Description, a.SubCategory.Type, a.SubCategory.IsArchived))
            .ToListAsync(cancellationToken);

    private async Task<CopyPlan> Plan(int budgetId, Request request, List<Source> sources, CancellationToken cancellationToken)
    {
        var to = request.To;
        var taken = (await db.Allocations.Where(a => a.BudgetId == budgetId && a.Year == to.Year && a.Month == to.Month).Select(a => a.SubCategoryId).ToListAsync(cancellationToken)).ToHashSet();
        var suggestions = request.Funds == FundCopy.Suggested ? await Suggestions(budgetId, to, cancellationToken) : [];
        var lines = sources.Select(s => new Line(s.SubCategoryId, suggestions.GetValueOrDefault(s.SubCategoryId, s.Amount), s.Description)).ToList();
        var reasons = sources.Zip(lines, (source, line) => Skip(source, line, taken)).ToList();
        return new CopyPlan(
            [.. lines.Where((_, i) => reasons[i] is null)],
            [.. lines.Select((line, i) => (line, Reason: reasons[i])).Where(l => l.Reason is not null).Select(l => new SkippedAllocation(l.line.SubCategoryId, l.Reason!.Value))]);
    }

    // Never over what the target already has; a fund with nothing left to save is covered.
    private static SkipReason? Skip(Source source, Line line, HashSet<int> taken) => source switch
    {
        { IsArchived: true } => SkipReason.Archived,
        _ when taken.Contains(source.SubCategoryId) => SkipReason.AlreadyAllocated,
        _ when line.Amount == 0 => SkipReason.FundCovered,
        _ => null,
    };

    // SuggestedContribution(target) of every fund with an active target (catalog §4.5), with the numbers as they are now.
    private async Task<Dictionary<int, decimal>> Suggestions(int budgetId, YearMonth to, CancellationToken cancellationToken)
    {
        var targets = await db.SinkingFundTargets.AsNoTracking()
            .Where(t => t.BudgetId == budgetId && t.State == CycleState.Active && t.SubCategory.Type == SubCategoryType.SinkingFund)
            .ToListAsync(cancellationToken);
        var ledger = await balances.Envelopes(budgetId, to, cancellationToken);
        return targets.ToDictionary(t => t.SubCategoryId, t => FundProgress.Of(t.Cycle, ledger.Month(t.SubCategoryId, to), to).SuggestedContribution);
    }

    // UC-042 when the month has no budget yet (the pool must have it, C14); UC-019 when it has one.
    private async Task<Result<(decimal MonthBudget, decimal LeftToAssign)>> Room(int budgetId, YearMonth to, MonthBudget? target, decimal total, CancellationToken cancellationToken)
    {
        if (target is null)
        {
            return total == 0 ? (0m, 0m) : await NewMonthBudget(budgetId, to, total, cancellationToken);
        }

        var allocated = await MonthPlans.Allocated(db, budgetId, to, cancellationToken) + total;
        return allocated > target.Amount
            ? Result.Fail($"Assignments for {to} would exceed the month budget by {Money.Format(allocated - target.Amount)}")
            : (target.Amount, target.Amount - allocated);
    }

    private async Task<Result<(decimal MonthBudget, decimal LeftToAssign)>> NewMonthBudget(int budgetId, YearMonth to, decimal total, CancellationToken cancellationToken)
    {
        var pool = await balances.Pool(budgetId, cancellationToken);
        var after = pool.WithMonthBudget(to, total).EnsureNeverNegative();
        if (after.IsFailed)
        {
            return Result.Fail($"{after.Errors[0].Message}; this month can take at most {Money.Format(pool.CanRaiseBy(to))}");
        }

        db.MonthBudgets.Add(MonthBudget.Create(budgetId, to, total));
        return (total, 0m);
    }

    private sealed record Request(YearMonth From, YearMonth To, FundCopy Funds);

    private sealed record Source(int SubCategoryId, decimal Amount, string? Description, SubCategoryType Type, bool IsArchived);

    private sealed record Line(int SubCategoryId, decimal Amount, string? Description);

    private sealed record CopyPlan(List<Line> Lines, List<SkippedAllocation> Skipped);
}
