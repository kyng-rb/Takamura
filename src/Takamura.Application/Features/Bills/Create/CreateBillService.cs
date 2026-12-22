using FluentResults;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Features.Balances;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.Bills.Create;

public sealed record BillLineInput(int? SubCategoryId, decimal? Amount, string? Description, decimal? Quantity);

public sealed record CreateBillInput(int BudgetId, DateOnly? Date, string? Merchant, string? Description, string? Currency, IReadOnlyList<BillLineInput>? Lines);

/// <summary>A line as recorded: <see cref="OriginalAmount"/> in the bill's currency, <see cref="Amount"/> in dollars (DEC-022).</summary>
public sealed record CreatedBillLine(int Position, int SubCategoryId, string SubCategory, string? Description, decimal? Quantity, decimal OriginalAmount, decimal Amount);

/// <summary>UC-025's answer: <see cref="Currency"/> is the bill's; <see cref="Total"/> and each line's amount are in dollars.</summary>
public sealed record CreatedBill(
    int Id,
    DateOnly Date,
    string Merchant,
    string Description,
    Currency Currency,
    decimal OriginalTotal,
    decimal Total,
    string RowVersion,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<CreatedBillLine> Lines) : IVersioned;

/// <summary>
/// UC-025: a receipt with its lines, each on its envelope, saved together (C9). Spending on an empty envelope is allowed:
/// the money was already spent, so the bill only warns (C11, README Rule 2).
/// </summary>
public sealed class CreateBillService(TakamuraDbContext db, BudgetAccess access, BalanceCalculator balances, TimeProvider time)
{
    public async Task<Result<CreatedBill>> Handle(CreateBillInput input, CancellationToken cancellationToken)
    {
        var request = Validate(input, Calendar.Today(time));
        if (request.IsFailed)
        {
            return request.ToResult();
        }

        var allowed = await access.CanWrite(input.BudgetId, cancellationToken);
        return allowed.IsFailed ? allowed : await Record(input.BudgetId, request.Value, cancellationToken);
    }

    private static Result<Request> Validate(CreateBillInput input, DateOnly today)
    {
        var date = Calendar.Past(input.Date, today);
        var merchant = Text.Required(input.Merchant, "Merchant");
        var description = Text.Required(input.Description, "Description");
        var currency = BillFields.Currency(input.Currency);
        var lines = input.Lines ?? [];
        var errors = Result.Merge(date.ToResult(), merchant.ToResult(), description.ToResult(), currency.ToResult()).Errors.Select(e => e.Message).ToList();
        errors.AddRange(lines.Count switch
        {
            0 => ["A bill needs at least 1 line"],
            > Bill.MaxLines => [$"A bill can have at most {Bill.MaxLines} lines"],
            _ => lines.SelectMany((line, index) => Errors(line, $" on line {index + 1}")),
        });
        return errors.Count > 0
            ? Result.Fail(errors)
            : new Request(date.Value, merchant.Value, description.Value, currency.Value, [.. lines.Select(ToLine)]);
    }

    private static IEnumerable<string> Errors(BillLineInput line, string where)
    {
        var id = line.SubCategoryId is null ? Result.Fail($"SubCategory id is required{where}") : Result.Ok();
        var amount = Money.Amount(line.Amount, a => a > 0, "must be greater than 0", where);
        return Result.Merge(id, amount.ToResult(), BillFields.Optional(line.Description, where).ToResult(), BillFields.Quantity(line.Quantity, where).ToResult())
            .Errors.Select(e => e.Message);
    }

    private static NewBillLine ToLine(BillLineInput line) =>
        new(line.SubCategoryId!.Value, line.Amount!.Value, BillFields.Optional(line.Description, string.Empty).Value, line.Quantity);

    private async Task<Result<CreatedBill>> Record(int budgetId, Request request, CancellationToken cancellationToken)
    {
        var envelopes = await Envelopes(budgetId, request.Lines, cancellationToken);
        var rate = (await BalanceCalculator.Rates(cancellationToken)).On(request.Currency, request.Date);
        if (envelopes.IsFailed || rate is null)
        {
            return envelopes.IsFailed ? envelopes.ToResult() : Result.Fail(RateTable.Missing(request.Date));
        }

        var bill = Bill.Create(budgetId, request.Date, request.Merchant, request.Description, request.Currency, request.Lines);
        db.Bills.Add(bill);
        await db.SaveChangesAsync(cancellationToken);

        var originals = request.Lines.Select(l => l.Amount).ToList();
        var usd = BillConversion.ToUsd(originals, rate.Value);
        var lines = bill.Lines.OrderBy(l => l.Position).Zip(usd, (l, amount) =>
            new CreatedBillLine(l.Position, l.SubCategoryId, envelopes.Value[l.SubCategoryId], l.Description, l.Quantity, l.OriginalAmount, amount)).ToList();
        var warnings = await Warnings(budgetId, request.Date, lines, cancellationToken);
        return new CreatedBill(
            bill.Id, bill.Date, bill.Merchant, bill.Description, bill.Currency, originals.Sum(), usd.Sum(), RowVersions.Format(bill.RowVersion), warnings, lines);
    }

    // Every line on an envelope of this budget (C1: a body id not found is a 400) that is not archived (C12).
    private async Task<Result<Dictionary<int, string>>> Envelopes(int budgetId, IReadOnlyList<NewBillLine> lines, CancellationToken cancellationToken)
    {
        var ids = lines.Select(l => l.SubCategoryId).Distinct().ToList();
        var envelopes = await db.SubCategories.Where(s => ids.Contains(s.Id) && s.Category.BudgetId == budgetId)
            .ToDictionaryAsync(s => s.Id, s => (s.Description, s.IsArchived), cancellationToken);
        var errors = lines.Select((line, index) => envelopes.TryGetValue(line.SubCategoryId, out var envelope)
                ? envelope.IsArchived ? $"SubCategory {envelope.Description} is archived on line {index + 1}" : null
                : $"SubCategory does not exist on line {index + 1}")
            .OfType<string>().ToList();
        return errors.Count > 0 ? Result.Fail(errors) : envelopes.ToDictionary(e => e.Key, e => e.Value.Description);
    }

    // C11: one warning per envelope whose Available(s, m) is negative with this bill.
    private async Task<List<string>> Warnings(int budgetId, DateOnly date, IReadOnlyList<CreatedBillLine> lines, CancellationToken cancellationToken)
    {
        var month = YearMonth.Of(date);
        var ledger = await balances.Envelopes(budgetId, month, cancellationToken);
        return [.. lines.DistinctBy(l => l.SubCategoryId)
            .Select(l => (l.SubCategory, ledger.Month(l.SubCategoryId, month).Available))
            .Where(e => e.Available < 0)
            .Select(e => $"{e.SubCategory} is overspent by {Money.Format(-e.Available)} in {month}")];
    }

    private sealed record Request(DateOnly Date, string Merchant, string Description, Currency Currency, IReadOnlyList<NewBillLine> Lines);
}
