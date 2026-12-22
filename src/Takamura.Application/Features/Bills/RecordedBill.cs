using FluentResults;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Features.Balances;
using Takamura.Application.Features.ExchangeRates;
using Takamura.Application.Features.SinkingFunds;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.Bills;

public sealed record BillLineInput(int? SubCategoryId, decimal? Amount, string? Description, decimal? Quantity);

/// <summary>The body recording (UC-025) and correcting (UC-026) a bill share: correcting replaces the whole bill with it.</summary>
public sealed record BillBody(DateOnly? Date, string? Merchant, string? Description, string? Currency, IReadOnlyList<BillLineInput>? Lines);

/// <summary>A line as recorded: <see cref="OriginalAmount"/> in the bill's currency, <see cref="Amount"/> in dollars (DEC-022).</summary>
public sealed record RecordedBillLine(int Position, int SubCategoryId, string SubCategory, string? Description, decimal? Quantity, decimal OriginalAmount, decimal Amount);

/// <summary>What recording (UC-025) and correcting (UC-026) answer: <see cref="Currency"/> is the bill's; <see cref="Total"/> and each line's amount are in dollars.</summary>
public sealed record RecordedBill(
    int Id,
    DateOnly Date,
    string Merchant,
    string Description,
    Currency Currency,
    decimal OriginalTotal,
    decimal Total,
    string RowVersion,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<RecordedBillLine> Lines) : IVersioned;

/// <summary>A bill's body once checked (UC-025 steps 1–2), ready to record or to replace a bill with (UC-026).</summary>
internal sealed record BillDraft(DateOnly Date, string Merchant, string Description, Currency Currency, IReadOnlyList<NewBillLine> Lines);

/// <summary>What a bill says apart from its date, once checked: a schedule repeats it (UC-030).</summary>
internal sealed record BillContent(string Merchant, string Description, Currency Currency, IReadOnlyList<NewBillLine> Lines);

/// <summary>The checks and the answer recording and correcting a bill share.</summary>
internal static class BillDrafts
{
    /// <summary>Every input error together, in body order, lines named by their number (C8).</summary>
    public static Result<BillDraft> Validate(BillBody body, DateOnly today)
    {
        var day = Calendar.Past(body.Date, today);
        var content = Content(body.Merchant, body.Description, body.Currency, body.Lines);
        var valid = Result.Merge(day.ToResult(), content.ToResult());
        return valid.IsFailed
            ? valid
            : new BillDraft(day.Value, content.Value.Merchant, content.Value.Description, content.Value.Currency, content.Value.Lines);
    }

    /// <summary>Merchant, description, currency and 1 to 100 lines: every error together, lines named by their number (C8).</summary>
    public static Result<BillContent> Content(string? merchant, string? description, string? currency, IReadOnlyList<BillLineInput>? lines)
    {
        var name = Text.Required(merchant, "Merchant");
        var about = Text.Required(description, "Description");
        var money = BillFields.Currency(currency);
        var requested = lines ?? [];
        var errors = Result.Merge(name.ToResult(), about.ToResult(), money.ToResult()).Errors.Select(e => e.Message).ToList();
        errors.AddRange(requested.Count switch
        {
            0 => ["A bill needs at least 1 line"],
            > Bill.MaxLines => [$"A bill can have at most {Bill.MaxLines} lines"],
            _ => requested.SelectMany((line, index) => Errors(line, $" on line {index + 1}")),
        });
        return errors.Count > 0 ? Result.Fail(errors) : new BillContent(name.Value, about.Value, money.Value, [.. requested.Select(ToLine)]);
    }

    /// <summary>
    /// Every line on an envelope of this budget (C1: a body id not found is a 400) that takes new rows (C12), unless it is in
    /// <paramref name="alreadyOn"/>: a correction may keep a line on an envelope archived since. Answers each envelope's name.
    /// </summary>
    public static async Task<Result<Dictionary<int, string>>> Envelopes(
        TakamuraDbContext db, int budgetId, IReadOnlyList<NewBillLine> lines, IReadOnlySet<int> alreadyOn, CancellationToken cancellationToken)
    {
        var ids = lines.Select(l => l.SubCategoryId).Distinct().ToList();
        var envelopes = await db.SubCategories.Where(s => ids.Contains(s.Id) && s.Category.BudgetId == budgetId)
            .ToDictionaryAsync(s => s.Id, s => (s.Description, s.IsArchived), cancellationToken);
        var errors = lines.Select((line, index) => envelopes.TryGetValue(line.SubCategoryId, out var envelope)
                ? envelope.IsArchived && !alreadyOn.Contains(line.SubCategoryId) ? $"SubCategory {envelope.Description} is archived on line {index + 1}" : null
                : $"SubCategory does not exist on line {index + 1}")
            .OfType<string>().ToList();
        return errors.Count > 0 ? Result.Fail(errors) : envelopes.ToDictionary(e => e.Key, e => e.Value.Description);
    }

    /// <summary>The rate the bill is shown with (C4): dollars at 1 on its own date; a bill that can't be converted is not recorded.</summary>
    public static async Task<Result<RateOn>> Rate(TakamuraDbContext db, BillDraft draft, CancellationToken cancellationToken)
    {
        if (draft.Currency == Currency.USD)
        {
            return new RateOn(draft.Date, 1m);
        }

        return (await ExchangeRateResolver.Table(db, cancellationToken)).Find(draft.Date) is { } rate ? rate : Result.Fail(RateTable.Missing(draft.Date));
    }

    /// <summary>The bill as saved, in dollars, with a warning per envelope it leaves overspent and one for a stale rate (C11, UC-008).</summary>
    public static async Task<RecordedBill> Read(
        TakamuraDbContext db, BalanceCalculator balances, Bill bill, IReadOnlyDictionary<int, string> envelopes, RateOn rate, YearMonth now, CancellationToken cancellationToken)
    {
        var saved = bill.Lines.OrderBy(l => l.Position).ToList();
        var originals = saved.Select(l => l.OriginalAmount).ToList();
        var usd = BillConversion.ToUsd(originals, rate.Rate);
        var lines = saved.Zip(usd, (l, amount) =>
            new RecordedBillLine(l.Position, l.SubCategoryId, envelopes[l.SubCategoryId], l.Description, l.Quantity, l.OriginalAmount, amount)).ToList();
        List<string> warnings = [.. await Warnings(balances, bill.BudgetId, bill.Date, lines, cancellationToken), .. await Due(db, lines, now, cancellationToken)];
        if (rate.IsStaleOn(bill.Date))
        {
            warnings.Add(rate.StaleWarning(bill.Date));
        }

        return new RecordedBill(
            bill.Id, bill.Date, bill.Merchant, bill.Description, bill.Currency, originals.Sum(), usd.Sum(), RowVersions.Format(bill.RowVersion), warnings, lines);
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

    // UC-025, UC-037: a payment from a fund whose active cycle is due this month or earlier; closing it is a separate call.
    private static async Task<IEnumerable<string>> Due(TakamuraDbContext db, IReadOnlyList<RecordedBillLine> lines, YearMonth now, CancellationToken cancellationToken)
    {
        var ids = lines.Select(l => l.SubCategoryId).Distinct().ToList();
        var due = await db.SinkingFundTargets
            .Where(t => ids.Contains(t.SubCategoryId) && t.State == CycleState.Active && (t.DueYear < now.Year || (t.DueYear == now.Year && t.DueMonth <= now.Month)))
            .Select(t => t.SubCategoryId).ToListAsync(cancellationToken);
        return lines.DistinctBy(l => l.SubCategoryId).Where(l => due.Contains(l.SubCategoryId)).Select(l => $"{l.SubCategory} is due; close the cycle after paying");
    }

    private static async Task<List<string>> Warnings(
        BalanceCalculator balances, int budgetId, DateOnly date, IReadOnlyList<RecordedBillLine> lines, CancellationToken cancellationToken)
    {
        var month = YearMonth.Of(date);
        var ledger = await balances.Envelopes(budgetId, month, cancellationToken);
        return [.. lines.DistinctBy(l => l.SubCategoryId)
            .Select(l => (l.SubCategory, ledger.Month(l.SubCategoryId, month).Available))
            .Where(e => e.Available < 0)
            .Select(e => $"{e.SubCategory} is overspent by {Money.Format(-e.Available)} in {month}")];
    }
}
