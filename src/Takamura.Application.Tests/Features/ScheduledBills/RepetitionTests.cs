using Takamura.Application.Features.ScheduledBills;

namespace Takamura.Application.Tests.Features.ScheduledBills;

// UC-030: the days a schedule falls on, by how often it repeats.
public sealed class RepetitionTests
{
    [Theory]
    [InlineData(ScheduleFrequency.Once, "2027-03-10", "2027-03-10")]
    [InlineData(ScheduleFrequency.Weekly, "2027-01-29", "2027-01-29, 2027-02-05, 2027-02-12")]
    [InlineData(ScheduleFrequency.EveryTwoWeeks, "2027-12-24", "2027-12-24, 2028-01-07, 2028-01-21")]
    [InlineData(ScheduleFrequency.EverySixMonths, "2027-08-31", "2027-08-31, 2028-02-29, 2028-08-31, 2029-02-28")]
    [InlineData(ScheduleFrequency.Yearly, "2028-02-29", "2028-02-29, 2029-02-28, 2030-02-28, 2031-02-28, 2032-02-29")]
    public void Repeats_from_its_first_day(ScheduleFrequency frequency, string start, string expected)
    {
        var repeats = new Repetition(frequency, TestMoney.Day(start), null);
        var days = expected.Split(", ").Select(TestMoney.Day).ToList();

        Assert.Equal(days, Days(repeats, days.Count));
    }

    [Theory]
    [InlineData(10, "2027-01-15", "2027-02-10, 2027-03-10")]
    [InlineData(0, "2027-01-31", "2027-01-31, 2027-02-28, 2027-03-31")]
    public void Monthly_repeats_on_its_day_from_the_start_date(int day, string start, string expected) =>
        Assert.Equal(expected.Split(", ").Select(TestMoney.Day), Days(new Repetition(ScheduleFrequency.Monthly, TestMoney.Day(start), day), expected.Split(", ").Length));

    [Theory]
    [InlineData(ScheduleFrequency.EveryTwoWeeks, "2027-01-01", "2027-01-16", "2027-01-29")]
    [InlineData(ScheduleFrequency.EverySixMonths, "2027-01-15", "2027-05-20", "2027-07-15")]
    [InlineData(ScheduleFrequency.EverySixMonths, "2027-01-15", "2027-07-10", "2027-07-15")]
    [InlineData(ScheduleFrequency.EverySixMonths, "2027-01-15", "2027-07-16", "2028-01-15")]
    [InlineData(ScheduleFrequency.Yearly, "2027-03-15", "2028-01-10", "2028-03-15")]
    [InlineData(ScheduleFrequency.Yearly, "2027-03-15", "2026-01-01", "2027-03-15")]
    public void Counted_again_from_any_day_it_keeps_its_rhythm(ScheduleFrequency frequency, string start, string from, string expected) =>
        Assert.Equal(TestMoney.Day(expected), new Repetition(frequency, TestMoney.Day(start), null).OnOrAfter(TestMoney.Day(from)));

    [Fact]
    public void What_happens_once_has_no_second_day() =>
        Assert.Equal(TestMoney.Day("2027-03-11"), new Repetition(ScheduleFrequency.Once, TestMoney.Day("2027-03-10"), null).OnOrAfter(TestMoney.Day("2027-03-11")));

    private static List<DateOnly> Days(Repetition repeats, int count)
    {
        var days = new List<DateOnly> { repeats.OnOrAfter(DateOnly.MinValue) };
        while (days.Count < count)
        {
            days.Add(repeats.OnOrAfter(days[^1].AddDays(1)));
        }

        return days;
    }
}
