using Takamura.Application.Features.Balances;
using Takamura.Application.Features.Bills;

namespace Takamura.Application.Tests.Features.Balances;

// C4, DEC-017: the latest universal rate on or before the bill's date; dollars at 1.
public sealed class RateTableTests
{
    private static readonly RateTable Rates = new([new(new DateOnly(2027, 1, 1), 36.6m), new(new DateOnly(2027, 2, 1), 36.7m)]);

    [Theory]
    [InlineData(2027, 1, 1, "36.6")]
    [InlineData(2027, 1, 31, "36.6")]
    [InlineData(2027, 2, 1, "36.7")]
    [InlineData(2028, 6, 1, "36.7")]
    public void Uses_the_latest_rate_on_or_before_the_date(int year, int month, int day, string rate) =>
        Assert.Equal(decimal.Parse(rate, System.Globalization.CultureInfo.InvariantCulture), Rates.On(Currency.NIO, new DateOnly(year, month, day)));

    [Fact]
    public void Has_no_rate_before_the_first_and_dollars_need_none()
    {
        Assert.Null(Rates.On(Currency.NIO, new DateOnly(2026, 12, 31)));
        Assert.Null(Rates.ToUsd(Currency.NIO, new DateOnly(2026, 12, 31), [10m]));
        Assert.Equal(1m, RateTable.Empty.On(Currency.USD, new DateOnly(2026, 12, 31)));
        Assert.Equal([1m], Rates.ToUsd(Currency.NIO, new DateOnly(2027, 2, 1), [36.7m]));
    }
}
