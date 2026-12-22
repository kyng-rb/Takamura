using Takamura.Application.Common;

namespace Takamura.Application.Features.Balances;

/// <summary>A bill's lines in dollars, converted on every read and never stored (C4, DEC-022, NFR-DATA-02).</summary>
public static class BillConversion
{
    /// <summary>
    /// Each line is rounded on its own; the difference against the rounded total goes to the largest line
    /// (the first one on a tie), so the lines always add up to the bill.
    /// </summary>
    public static IReadOnlyList<decimal> ToUsd(IReadOnlyList<decimal> originalAmounts, decimal rate)
    {
        var lines = originalAmounts.Select(amount => Money.Round(amount / rate)).ToArray();
        var difference = Money.Round(originalAmounts.Sum() / rate) - lines.Sum();
        var largest = originalAmounts.Select((amount, index) => (amount, index)).MaxBy(line => line.amount).index;
        lines[largest] += difference;
        return lines;
    }
}
