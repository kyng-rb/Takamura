using Takamura.Application.Common;
using Takamura.Application.Features.Balances;

namespace Takamura.Application.Features.SinkingFunds;

/// <summary>A cycle as the formulas need it: an amount due in month D, started in month S (S ≤ D).</summary>
public sealed record FundCycle(decimal TargetAmount, YearMonth Start, YearMonth Due, Recurrence Recurrence, CycleState State);

/// <summary>Catalog §4.5, first that applies: NotStarted · Overdue · Funded · OnTrack · Behind. NoTarget: a fund with no cycle for the month.</summary>
public enum FundStatus
{
    NoTarget,
    NotStarted,
    Overdue,
    Funded,
    OnTrack,
    Behind,
}

/// <summary><see cref="Percent"/> is Available ÷ target × 100 to one decimal, not capped: an overfunded fund shows more than 100 (UC-036).</summary>
public sealed record FundMonth(int MonthsLeft, decimal Remaining, decimal SuggestedContribution, decimal? EvenSplit, decimal Percent, FundStatus Status);

/// <summary>
/// Catalog §4.5, pure. "Remaining ÷ months left" uses CarriedIn, so the suggestion stays the same all month and corrects
/// itself after a skipped month, an extra contribution or an early partial payment (UC-035).
/// </summary>
public static class FundProgress
{
    public static FundMonth Of(FundCycle cycle, EnvelopeMonth envelope, YearMonth month)
    {
        var monthsLeft = month > cycle.Due ? 1 : cycle.Due.MonthsSince(month) + 1;
        var remaining = Math.Max(0, cycle.TargetAmount - envelope.CarriedIn);
        var suggested = month < cycle.Start ? 0 : Money.Round(remaining / monthsLeft);
        decimal? evenSplit = cycle.Recurrence == Recurrence.Yearly ? Money.Round(cycle.TargetAmount / 12) : null;
        var percent = Math.Round(envelope.Available / cycle.TargetAmount * 100, 1, MidpointRounding.AwayFromZero);
        return new FundMonth(monthsLeft, remaining, suggested, evenSplit, percent, Status(cycle, envelope, month, suggested));
    }

    private static FundStatus Status(FundCycle cycle, EnvelopeMonth envelope, YearMonth month, decimal suggested) =>
        month < cycle.Start ? FundStatus.NotStarted
        : IsOverdue(cycle, month) ? FundStatus.Overdue
        : Saving(envelope, cycle.TargetAmount, suggested);

    private static bool IsOverdue(FundCycle cycle, YearMonth month) => month > cycle.Due && cycle.State == CycleState.Active;

    private static FundStatus Saving(EnvelopeMonth envelope, decimal targetAmount, decimal suggested) =>
        envelope.Available >= targetAmount ? FundStatus.Funded
        : envelope.Assigned >= suggested ? FundStatus.OnTrack
        : FundStatus.Behind;
}
