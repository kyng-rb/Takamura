using FluentResults;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Features.Bills;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Features.Categories;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.Balances.CashBalance;

/// <summary>Neither year nor month: today, the current month in GMT-6 (C5). Both: the end of that month.</summary>
public sealed record RetrieveCashBalanceInput(int BudgetId, int? Year, int? Month);

public sealed record SavedEnvelope(int SubCategoryId, string SubCategory, SubCategoryType Type, decimal Available);

/// <summary>
/// UC-044: the money that should be in the account and where it sits in the plan. <see cref="Total"/> is money in − money out − every bill
/// (catalog §4.4); bills with no rate count 0, so <see cref="MissingRateBills"/> says how many make it higher than the real account.
/// </summary>
public sealed record CashBalance(
    int Year,
    int Month,
    string Currency,
    decimal Pool,
    decimal Unassigned,
    decimal Regular,
    decimal Saving,
    decimal SinkingFunds,
    decimal Total,
    IReadOnlyList<SavedEnvelope> BySubCategory,
    int MissingRateBills);

/// <summary>UC-044: read only, computed on every read from catalog §4.2 and §4.3, for any member.</summary>
public sealed class RetrieveCashBalanceService(TakamuraDbContext db, BudgetAccess access, BalanceCalculator balances, TimeProvider time)
{
    public async Task<Result<CashBalance>> Handle(RetrieveCashBalanceInput input, CancellationToken cancellationToken)
    {
        var month = Month(input, Calendar.ThisMonth(time));
        return await access.Read(
            input.BudgetId, [.. month.Errors.Select(e => e.Message)], async () => Result.Ok(await Read(input.BudgetId, month.ValueOrDefault, cancellationToken)), cancellationToken);
    }

    private static Result<YearMonth> Month(RetrieveCashBalanceInput input, YearMonth now) => (input.Year, input.Month) switch
    {
        (null, null) => now,
        ({ } year, { } month) => YearMonth.Create(year, month).Bind(m => m > now ? Result.Fail<YearMonth>("Month must not be in the future") : m),
        _ => Result.Fail("Year and month go together"),
    };

    private async Task<CashBalance> Read(int budgetId, YearMonth month, CancellationToken cancellationToken)
    {
        var pool = (await balances.Pool(budgetId, cancellationToken)).Statement(month).Balance;
        var ledger = await balances.Envelopes(budgetId, month, cancellationToken);
        var envelopes = (await EnvelopeTree.Load(db, budgetId, cancellationToken)).Select(e => (e.Id, e.Name, e.Type, ledger.Month(e.Id, month).Available)).ToList();
        decimal Of(SubCategoryType type) => envelopes.Where(e => e.Type == type).Sum(e => e.Available);
        var unassigned = await Unassigned(budgetId, month, cancellationToken);
        var (regular, saving, funds) = (Of(SubCategoryType.Regular), Of(SubCategoryType.Saving), Of(SubCategoryType.SinkingFund));
        return new CashBalance(
            month.Year, month.Month, "USD", pool, unassigned, regular, saving, funds, pool + unassigned + regular + saving + funds,
            [.. envelopes.Where(e => e.Type != SubCategoryType.Regular).Select(e => new SavedEnvelope(e.Id, e.Name, e.Type, e.Available))],
            await MissingRateBills(budgetId, month, cancellationToken));
    }

    // Σ LeftToAssign(k) for k ≤ m: month budgets taken from the pool but not given to any envelope yet.
    private async Task<decimal> Unassigned(int budgetId, YearMonth month, CancellationToken cancellationToken)
    {
        var taken = await db.MonthBudgets.Where(b => b.BudgetId == budgetId && (b.Year < month.Year || (b.Year == month.Year && b.Month <= month.Month)))
            .SumAsync(b => b.Amount, cancellationToken);
        var assigned = await db.Allocations.Where(a => a.BudgetId == budgetId && (a.Year < month.Year || (a.Year == month.Year && a.Month <= month.Month)))
            .SumAsync(a => a.Amount, cancellationToken);
        return taken - assigned;
    }

    private async Task<int> MissingRateBills(int budgetId, YearMonth month, CancellationToken cancellationToken)
    {
        var last = month.LastDay;
        var foreign = await db.Bills.Where(b => b.BudgetId == budgetId && b.Currency != Currency.USD && b.Date <= last)
            .Select(b => new { b.Currency, b.Date }).ToListAsync(cancellationToken);
        var rates = await BalanceCalculator.Rates(cancellationToken);
        return foreign.Count(b => rates.On(b.Currency, b.Date) is null);
    }
}
