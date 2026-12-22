using Takamura.Application.Features.Balances;

namespace Takamura.Application.Tests.Features.Balances;

// C4, NFR-DATA-02: each line rounded half away from zero; the difference to the rounded total goes to the largest line.
public sealed class BillConversionTests
{
    [Fact]
    public void Dollars_stay_as_they_are() => Assert.Equal([10.25m, 3m], BillConversion.ToUsd([10.25m, 3m], 1m));

    [Fact]
    public void Lines_that_do_not_add_up_give_the_difference_to_the_largest_line()
    {
        // 3 × 10 NIO at 3: each line is 3.33, the total is 10.00, so the first largest line gets the extra cent.
        Assert.Equal([3.34m, 3.33m, 3.33m], BillConversion.ToUsd([10m, 10m, 10m], 3m));
    }

    [Fact]
    public void The_largest_line_takes_the_difference_wherever_it_is()
    {
        var usd = BillConversion.ToUsd([10m, 20m, 10m], 3m);

        Assert.Equal([3.33m, 6.67m, 3.33m], usd);
        Assert.Equal(13.33m, usd.Sum());
    }

    [Fact]
    public void A_midpoint_rounds_away_from_zero() => Assert.Equal([0.01m], BillConversion.ToUsd([0.01m], 2m));
}
