using FluentResults;

namespace Takamura.Application.Common;

/// <summary>Today, for everyone, in GMT-6 with no daylight saving (C5, DEC-016).</summary>
public static class Calendar
{
    public static readonly TimeSpan Offset = TimeSpan.FromHours(-6);

    public static DateOnly Today(TimeProvider time) => DateOnly.FromDateTime(time.GetUtcNow().ToOffset(Offset).DateTime);

    public static YearMonth ThisMonth(TimeProvider time) => YearMonth.Of(Today(time));

    /// <summary>The date of something that already happened: a bill or a pool entry (C5).</summary>
    public static Result<DateOnly> Past(DateOnly? date, DateOnly today)
    {
        if (date is not { } value)
        {
            return Result.Fail("Date is required");
        }

        if (value.Year is < YearMonth.FirstYear or > YearMonth.LastYear)
        {
            return Result.Fail($"Date must be between {YearMonth.FirstYear} and {YearMonth.LastYear}");
        }

        return value > today ? Result.Fail("Date must not be in the future") : value;
    }
}
