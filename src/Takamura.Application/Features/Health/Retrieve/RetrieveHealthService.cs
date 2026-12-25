using FluentResults;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Features.Balances;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Features.ExchangeRates;
using Takamura.Application.Features.ScheduledBills;
using Takamura.Application.Features.SinkingFunds;
using Takamura.Application.Features.SinkingFunds.RetrieveProgress;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.Health.Retrieve;

public sealed record RetrieveHealthInput(int BudgetId, int? Year = null, int? Month = null);

/// <summary>
/// UC-038: is this month's budget in order, and what needs attention? Read only and computed from what the other reports compute;
/// SchedulesHealthy is today's state for any month asked, NoStaleRates uses today's rate table (DEC-022).
/// </summary>
public sealed class RetrieveHealthService(TakamuraDbContext db, BudgetAccess access, BalanceCalculator balances, RetrieveProgressService progress, TimeProvider time)
{
    public async Task<Result<MonthHealth>> Handle(RetrieveHealthInput input, CancellationToken cancellationToken)
    {
        var month = Calendar.Month(input.Year, input.Month, Calendar.ThisMonth(time));
        return await access.Read(input.BudgetId, month, m => Read(input.BudgetId, m, cancellationToken), cancellationToken);
    }

    private async Task<MonthHealth> Read(int budgetId, YearMonth month, CancellationToken cancellationToken)
    {
        var ledger = await balances.Envelopes(budgetId, month, cancellationToken);
        var envelopes = await EnvelopeTree.Load(db, budgetId, cancellationToken);
        List<HealthCheck> checks =
        [
            await MonthClosed(budgetId, month, cancellationToken),
            NoOverspending(envelopes.Select(e => (e, ledger.Month(e.Id, month).Available))),
            SinkingFundsOnTrack(await progress.Report(budgetId, month, cancellationToken)),
            await PaidFromFund(budgetId, month, ledger, cancellationToken),
            await SchedulesHealthy(budgetId, cancellationToken),
            await NoStaleRates(budgetId, month, cancellationToken),
        ];
        return new MonthHealth(month.ToString(), checks.TrueForAll(c => c.Ok), checks);
    }

    // C15, DEC-013: a closed month was assigned exactly.
    private async Task<HealthCheck> MonthClosed(int budgetId, YearMonth month, CancellationToken cancellationToken)
    {
        var monthBudget = await db.MonthBudgets.AsNoTracking().Where(m => m.BudgetId == budgetId && m.Year == month.Year && m.Month == month.Month)
            .Select(m => new { m.Id, m.Amount, m.State }).SingleOrDefaultAsync(cancellationToken);
        if (monthBudget is null)
        {
            return new HealthCheck(HealthCode.MonthClosed, false, $"{month} has no month budget", []);
        }

        if (monthBudget.State == Months.MonthBudgetState.Closed)
        {
            return new HealthCheck(HealthCode.MonthClosed, true, $"{month} is closed", []);
        }

        var unassigned = monthBudget.Amount - await Months.MonthPlans.Allocated(db, budgetId, month, cancellationToken);
        return new HealthCheck(HealthCode.MonthClosed, false, $"{month} is open with {Money.Format(unassigned)} unassigned", [new HealthItem(monthBudget.Id, month.ToString(), unassigned)]);
    }

    // UC-033: the amount is how much each envelope is overspent by.
    private static HealthCheck NoOverspending(IEnumerable<(EnvelopeNode Envelope, decimal Available)> envelopes)
    {
        var overspent = envelopes.Where(e => e.Available < 0).Select(e => new HealthItem(e.Envelope.Id, e.Envelope.Name, -e.Available)).ToList();
        return Listed(HealthCode.NoOverspending, overspent, "No envelope is overspent", "envelope is overspent", "envelopes are overspent");
    }

    // UC-036: the amount is what each fund still needs.
    private static HealthCheck SinkingFundsOnTrack(SinkingFundsReport report)
    {
        var late = report.Funds.Where(f => f.Status is FundStatus.Behind or FundStatus.Overdue).Select(f => new HealthItem(f.SubCategoryId, f.SubCategory, f.Remaining)).ToList();
        return Listed(HealthCode.SinkingFundsOnTrack, late, "Every fund is on track", "fund is behind or overdue", "funds are behind or overdue");
    }

    // Goal 3: a cycle closed this month whose payment left its fund below zero; the amount is how far below.
    private async Task<HealthCheck> PaidFromFund(int budgetId, YearMonth month, EnvelopeLedger ledger, CancellationToken cancellationToken)
    {
        var closed = await db.SinkingFundTargets.AsNoTracking()
            .Where(t => t.BudgetId == budgetId && t.State == CycleState.Closed && t.ClosedYear == month.Year && t.ClosedMonth == month.Month)
            .OrderBy(t => t.SubCategory.Description)
            .Select(t => new { t.Id, t.SubCategoryId, t.SubCategory.Description })
            .ToListAsync(cancellationToken);
        var overspent = closed.Select(c => (Cycle: c, ledger.Month(c.SubCategoryId, month).Available)).Where(c => c.Available < 0)
            .Select(c => new HealthItem(c.Cycle.Id, c.Cycle.Description, -c.Available)).ToList();
        return Listed(
            HealthCode.PaidFromFund, overspent, "Every cycle closed this month was paid from its fund", "cycle closed this month overspent its fund", "cycles closed this month overspent their funds");
    }

    // UC-030: today's state, whatever month is asked.
    private async Task<HealthCheck> SchedulesHealthy(int budgetId, CancellationToken cancellationToken)
    {
        var paused = await db.ScheduledBills.AsNoTracking()
            .Where(s => s.BudgetId == budgetId && s.LastError != null)
            .Where(ScheduledBill.NotEnded)
            .OrderBy(s => s.Merchant).ThenBy(s => s.Id)
            .Select(s => new HealthItem(s.Id, s.Merchant, null))
            .ToListAsync(cancellationToken);
        return Listed(HealthCode.SchedulesHealthy, paused, "No scheduled bill is paused", "scheduled bill is paused", "scheduled bills are paused");
    }

    // UC-008: with today's table a bill with no rate, or one more than 31 days older than the bill, fails; the amount is its original total.
    private async Task<HealthCheck> NoStaleRates(int budgetId, YearMonth month, CancellationToken cancellationToken)
    {
        var rates = await ExchangeRateResolver.Table(db, cancellationToken);
        var stale = (await ExchangeRateResolver.ForeignBills(db, budgetId, month.FirstDay, month.LastDay, cancellationToken))
            .Where(b => rates.Find(b.Date) is not { } rate || rate.IsStaleOn(b.Date))
            .OrderBy(b => b.Date).ThenBy(b => b.Id)
            .Select(b => new HealthItem(b.Id, b.Merchant, b.OriginalTotal))
            .ToList();
        return Listed(HealthCode.NoStaleRates, stale, "Every bill in córdobas has a recent rate", "bill in córdobas has no rate or a stale one", "bills in córdobas have no rate or a stale one");
    }

    // A check that passes when it lists nothing; its detail counts what it lists.
    private static HealthCheck Listed(HealthCode code, List<HealthItem> items, string none, string one, string many) =>
        new(code, items.Count == 0, items.Count switch { 0 => none, 1 => $"1 {one}", _ => $"{items.Count} {many}" }, items);
}
