using Takamura.Application.Common;

namespace Takamura.Application.Tests.Common;

public sealed class YearMonthTests
{
    [Theory]
    [InlineData(2027, 0, "Month must be between 1 and 12")]
    [InlineData(2027, 13, "Month must be between 1 and 12")]
    [InlineData(1999, 1, "Year must be between 2000 and 2100")]
    [InlineData(2101, 1, "Year must be between 2000 and 2100")]
    public void Rejects_a_month_out_of_range(int year, int month, string error) =>
        Assert.Equal(error, Assert.Single(YearMonth.Create(year, month).Errors).Message);

    [Fact]
    public void Reports_both_parts_when_both_are_wrong() =>
        Assert.Equal(2, YearMonth.Create(1999, 13).Errors.Count);

    [Theory]
    [InlineData(2000, 1)]
    [InlineData(2100, 12)]
    public void Accepts_the_edges(int year, int month) => Assert.True(YearMonth.Create(year, month).IsSuccess);

    [Fact]
    public void Steps_across_years_and_prints_as_messages_do()
    {
        var december = new YearMonth(2026, 12);

        Assert.Equal("2027-01", december.Next().ToString());
        Assert.Equal("2026-11", december.Previous().ToString());
        Assert.Equal(new YearMonth(2026, 12), new YearMonth(2027, 1).Previous());
        Assert.True(december < december.Next());
        Assert.True(december.Next() > december);
        Assert.Equal(new YearMonth(2027, 2), YearMonth.Of(new DateOnly(2027, 2, 28)));
        Assert.Equal((new DateOnly(2027, 2, 1), new DateOnly(2027, 2, 28)), (new YearMonth(2027, 2).FirstDay, new YearMonth(2027, 2).LastDay));
    }
}
