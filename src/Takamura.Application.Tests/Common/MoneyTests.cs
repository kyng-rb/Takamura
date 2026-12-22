using Takamura.Application.Common;

namespace Takamura.Application.Tests.Common;

public sealed class MoneyTests
{
    [Theory]
    [InlineData("-50", "-$50.00")]
    [InlineData("1150", "$1,150.00")]
    [InlineData("0.5", "$0.50")]
    [InlineData("0", "$0.00")]
    public void Formats_dollars_as_messages_show_them(string amount, string expected) =>
        Assert.Equal(expected, Money.Format(decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture)));

    [Theory]
    [InlineData("10", true)]
    [InlineData("10.25", true)]
    [InlineData("10.250", true)]
    [InlineData("10.255", false)]
    public void Knows_when_an_amount_has_more_than_two_decimals(string amount, bool expected) =>
        Assert.Equal(expected, Money.HasCents(decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture)));

    [Theory]
    [InlineData("0.005", "0.01")]
    [InlineData("-0.005", "-0.01")]
    [InlineData("2.344", "2.34")]
    public void Rounds_half_away_from_zero(string amount, string expected) =>
        Assert.Equal(decimal.Parse(expected, System.Globalization.CultureInfo.InvariantCulture), Money.Round(decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture)));
}
