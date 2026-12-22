using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Features.Bills;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.Balances;

/// <summary>Reads a budget's money into the ledgers (catalog §4.2, §4.3). Nothing is stored per month: every read recomputes.</summary>
public sealed class BalanceCalculator(TakamuraDbContext db)
{
    public async Task<PoolLedger> Pool(int budgetId, CancellationToken cancellationToken)
    {
        var entries = await db.PoolEntries.AsNoTracking()
            .Where(e => e.BudgetId == budgetId)
            .GroupBy(e => new { e.Date.Year, e.Date.Month })
            .Select(g => new
            {
                g.Key.Year,
                g.Key.Month,
                In = g.Sum(e => e.Amount > 0 ? e.Amount : 0),
                Out = g.Sum(e => e.Amount < 0 ? e.Amount : 0),
            })
            .ToListAsync(cancellationToken);
        var monthBudgets = await db.MonthBudgets.AsNoTracking()
            .Where(m => m.BudgetId == budgetId)
            .Select(m => new { m.Year, m.Month, m.Amount })
            .ToListAsync(cancellationToken);

        var ledger = entries.Aggregate(PoolLedger.Empty, (pool, e) => pool.WithEntry(new(e.Year, e.Month), e.In).WithEntry(new(e.Year, e.Month), e.Out));
        return monthBudgets.Aggregate(ledger, (pool, m) => pool.WithMonthBudget(new(m.Year, m.Month), m.Amount));
    }

    /// <summary>Every envelope from the first month through <paramref name="through"/>: later months can't change these.</summary>
    public async Task<EnvelopeLedger> Envelopes(int budgetId, YearMonth through, CancellationToken cancellationToken)
    {
        var allocations = await db.Allocations.AsNoTracking()
            .Where(a => a.BudgetId == budgetId && (a.Year < through.Year || (a.Year == through.Year && a.Month <= through.Month)))
            .Select(a => new { a.SubCategoryId, a.Year, a.Month, a.Amount })
            .ToListAsync(cancellationToken);
        var lastDay = through.LastDay;
        var lines = await db.BillLines.AsNoTracking()
            .Where(l => l.Bill.BudgetId == budgetId && l.Bill.Date <= lastDay)
            .Select(l => new { l.BillId, l.Bill.Date, l.Bill.Currency, l.Position, l.SubCategoryId, l.OriginalAmount })
            .ToListAsync(cancellationToken);

        var ledger = allocations.Aggregate(EnvelopeLedger.Empty, (envelopes, a) => envelopes.WithAssigned(a.SubCategoryId, new(a.Year, a.Month), a.Amount));
        foreach (var bill in lines.GroupBy(l => l.BillId).Select(g => g.OrderBy(l => l.Position).ToList()))
        {
            var usd = ToUsd(bill[0].Currency, bill.Select(l => l.OriginalAmount).ToList());
            if (usd is null)
            {
                continue;
            }

            var month = YearMonth.Of(bill[0].Date);
            ledger = bill.Zip(usd).Aggregate(ledger, (envelopes, line) => envelopes.WithSpent(line.First.SubCategoryId, month, line.Second));
        }

        return ledger;
    }

    /// <summary>
    /// A bill's lines in dollars (C4, DEC-022), or null when its rate is missing: such a bill counts 0 (catalog §4.2).
    /// Rates for córdobas come with exchange rates (UC-007, build order step 8); until then a NIO bill has none.
    /// </summary>
    public static IReadOnlyList<decimal>? ToUsd(Currency currency, IReadOnlyList<decimal> originalAmounts) =>
        currency == Currency.USD ? BillConversion.ToUsd(originalAmounts, 1m) : null;
}
