using Takamura.Application.Features.Balances;
using Takamura.Application.Features.Bills;

namespace Takamura.Application.Features.ExchangeRates;

/// <summary>A stored rate: 1 USD = <paramref name="Rate"/> NIO from <paramref name="Date"/> on (DEC-017).</summary>
public sealed record RateOn(DateOnly Date, decimal Rate)
{
    public const int StaleAfterDays = 31;

    /// <summary>UC-008: an old rate may be right for an old bill, so this is a warning, never an error (C11).</summary>
    public bool IsStaleOn(DateOnly date) => date.DayNumber - Date.DayNumber > StaleAfterDays;

    public string StaleWarning(DateOnly date) => $"Exchange rate from {Date:yyyy-MM-dd} is more than {StaleAfterDays} days old on {date:yyyy-MM-dd}";
}

/// <summary>
/// The universal rates a bill in córdobas is converted with on read (C4, DEC-017, DEC-022): the latest on or before the bill's date.
/// Dollars convert at 1. <see cref="ExchangeRateResolver"/> loads it; every conversion goes through it (NFR-MAINT-01).
/// </summary>
public sealed class RateTable(IEnumerable<KeyValuePair<DateOnly, decimal>> rates)
{
    private readonly SortedList<DateOnly, decimal> _rates = new(rates.ToDictionary());

    public static RateTable Empty { get; } = new([]);

    /// <summary>The rate in force on <paramref name="date"/>: the latest stored on or before it, or null.</summary>
    public RateOn? Find(DateOnly date) =>
        _rates.LastOrDefault(r => r.Key <= date) is { Value: > 0 } rate ? new RateOn(rate.Key, rate.Value) : null;

    /// <summary>Córdobas per dollar on <paramref name="date"/>, or null when no rate exists on or before it.</summary>
    public decimal? On(Currency currency, DateOnly date) => currency == Currency.USD ? 1m : Find(date)?.Rate;

    /// <summary>A bill's lines in dollars, or null when its rate is missing: such a bill counts 0 (catalog §4.2).</summary>
    public IReadOnlyList<decimal>? ToUsd(Currency currency, DateOnly date, IReadOnlyList<decimal> originalAmounts) =>
        On(currency, date) is { } rate ? BillConversion.ToUsd(originalAmounts, rate) : null;

    public static string Missing(DateOnly date) => $"Exchange rate on or before {date:yyyy-MM-dd} does not exist";
}
