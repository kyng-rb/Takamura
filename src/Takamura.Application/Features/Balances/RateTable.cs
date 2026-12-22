using Takamura.Application.Features.Bills;

namespace Takamura.Application.Features.Balances;

/// <summary>
/// The universal rates a bill in córdobas is converted with on read (C4, DEC-017, DEC-022): the latest on or before the bill's date.
/// Dollars convert at 1. Rates are entered with exchange rates (UC-007, build order step 8).
/// </summary>
public sealed class RateTable(IEnumerable<KeyValuePair<DateOnly, decimal>> rates)
{
    private readonly SortedList<DateOnly, decimal> _rates = new(rates.ToDictionary());

    public static RateTable Empty { get; } = new([]);

    /// <summary>Córdobas per dollar on <paramref name="date"/>, or null when no rate exists on or before it.</summary>
    public decimal? On(Currency currency, DateOnly date) =>
        currency == Currency.USD ? 1m : _rates.LastOrDefault(r => r.Key <= date) is { Value: > 0 } rate ? rate.Value : null;

    /// <summary>A bill's lines in dollars, or null when its rate is missing: such a bill counts 0 (catalog §4.2).</summary>
    public IReadOnlyList<decimal>? ToUsd(Currency currency, DateOnly date, IReadOnlyList<decimal> originalAmounts) =>
        On(currency, date) is { } rate ? BillConversion.ToUsd(originalAmounts, rate) : null;

    public static string Missing(DateOnly date) => $"Exchange rate on or before {date:yyyy-MM-dd} does not exist";
}
