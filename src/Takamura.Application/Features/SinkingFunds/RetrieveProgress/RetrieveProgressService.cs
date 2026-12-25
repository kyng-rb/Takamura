using FluentResults;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Features.Balances;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Features.Categories;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.SinkingFunds.RetrieveProgress;

public sealed record RetrieveProgressInput(int BudgetId, int? Year, int? Month);

/// <summary>
/// One fund in one month (UC-036). With no cycle for the month the status is NoTarget and the target and computed fields are null.
/// The closed month is set only on a paid cycle, which can no longer change (UC-037).
/// </summary>
public sealed record SinkingFundMonth(
    int SubCategoryId,
    string SubCategory,
    decimal? TargetAmount,
    int? StartYear,
    int? StartMonth,
    int? DueYear,
    int? DueMonth,
    Recurrence? Recurrence,
    decimal Available,
    decimal CarriedIn,
    decimal AssignedThisMonth,
    int? MonthsLeft,
    decimal? Remaining,
    decimal? Percent,
    decimal? SuggestedContribution,
    decimal? EvenSplit,
    FundStatus Status,
    int? ClosedYear,
    int? ClosedMonth,
    string? RowVersion);

public sealed record FundTotals(decimal TargetAmount, decimal Available, decimal SuggestedContribution);

/// <summary>Every sinking fund in tree order (UC-010), in dollars (C3).</summary>
public sealed record SinkingFundsReport(string Currency, int Year, int Month, IReadOnlyList<SinkingFundMonth> Funds, FundTotals Totals);

/// <summary>
/// UC-035, UC-036: how much is in each fund, how much is left, what to assign this month and whether it is on track (catalog §4.5).
/// A past month uses the cycle that applied to it, so it shows that month's real status. Nothing is stored.
/// </summary>
public sealed class RetrieveProgressService(TakamuraDbContext db, BudgetAccess access, BalanceCalculator balances, TimeProvider time)
{
    public async Task<Result<SinkingFundsReport>> Handle(RetrieveProgressInput input, CancellationToken cancellationToken)
    {
        var month = Calendar.Month(input.Year, input.Month, Calendar.ThisMonth(time));
        return await access.Read(input.BudgetId, month, m => Report(input.BudgetId, m, cancellationToken), cancellationToken);
    }

    /// <summary>The report itself, for a caller that already checked access (UC-038).</summary>
    public async Task<SinkingFundsReport> Report(int budgetId, YearMonth month, CancellationToken cancellationToken)
    {
        var funds = (await EnvelopeTree.Load(db, budgetId, cancellationToken)).Where(e => e.Type == SubCategoryType.SinkingFund);
        var cycles = (await db.SinkingFundTargets.AsNoTracking().Where(t => t.BudgetId == budgetId).ToListAsync(cancellationToken)).ToLookup(t => t.SubCategoryId);
        var ledger = await balances.Envelopes(budgetId, month, cancellationToken);
        var rows = funds
            .Select(f => (Fund: f, Cycle: CycleFor(cycles[f.Id], month), Envelope: ledger.Month(f.Id, month)))
            .Where(f => !f.Fund.IsArchived || f.Cycle is not null || f.Envelope.Available != 0)
            .Select(f => Row(f.Fund, f.Cycle, f.Envelope, month))
            .ToList();
        var totals = new FundTotals(rows.Sum(r => r.TargetAmount ?? 0), rows.Sum(r => r.Available), rows.Sum(r => r.SuggestedContribution ?? 0));
        return new SinkingFundsReport("USD", month.Year, month.Month, rows, totals);
    }

    // The closed cycle that covers the month, else the active one (UC-036).
    private static SinkingFundTarget? CycleFor(IEnumerable<SinkingFundTarget> cycles, YearMonth month) =>
        cycles.FirstOrDefault(c => c.State == CycleState.Closed && c.Covers(month)) ?? cycles.FirstOrDefault(c => c.State == CycleState.Active);

    private static SinkingFundMonth Row(EnvelopeNode fund, SinkingFundTarget? cycle, EnvelopeMonth envelope, YearMonth month)
    {
        if (cycle is null)
        {
            return new SinkingFundMonth(
                fund.Id, fund.Name, null, null, null, null, null, null, envelope.Available, envelope.CarriedIn, envelope.Assigned, null, null, null, null, null, FundStatus.NoTarget, null, null, null);
        }

        var progress = FundProgress.Of(cycle.Cycle, envelope, month);
        return new SinkingFundMonth(
            fund.Id, fund.Name, cycle.TargetAmount, cycle.StartYear, cycle.StartMonth, cycle.DueYear, cycle.DueMonth, cycle.Recurrence,
            envelope.Available, envelope.CarriedIn, envelope.Assigned, progress.MonthsLeft, progress.Remaining, progress.Percent,
            progress.SuggestedContribution, progress.EvenSplit, progress.Status, cycle.ClosedYear, cycle.ClosedMonth, RowVersions.Format(cycle.RowVersion));
    }
}
