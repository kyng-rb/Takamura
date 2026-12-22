using Takamura.Application.Common;

namespace Takamura.Application.Tests.Common;

// C5: today is worked out in GMT-6 for everyone, and nothing that happened can be dated after it.
public sealed class CalendarTests
{
    [Theory]
    [InlineData("2027-01-01T05:59:59Z", 2026, 12, 31)]
    [InlineData("2027-01-01T06:00:00Z", 2027, 1, 1)]
    public void Today_is_the_date_in_gmt_minus_6(string utc, int year, int month, int day) =>
        Assert.Equal(new DateOnly(year, month, day), Calendar.Today(TestTime.At(utc)));

    [Theory]
    [InlineData(null, "Date is required")]
    [InlineData("1999-12-31", "Date must be between 2000 and 2100")]
    [InlineData("2027-03-02", "Date must not be in the future")]
    public void Rejects_a_date_that_did_not_happen(string? date, string error) =>
        Assert.Equal(error, Assert.Single(Calendar.Past(Parse(date), new DateOnly(2027, 3, 1)).Errors).Message);

    [Fact]
    public void Today_itself_is_allowed() =>
        Assert.Equal(new DateOnly(2027, 3, 1), Calendar.Past(new DateOnly(2027, 3, 1), new DateOnly(2027, 3, 1)).Value);

    private static DateOnly? Parse(string? date) => date is null ? null : DateOnly.Parse(date, System.Globalization.CultureInfo.InvariantCulture);
}
