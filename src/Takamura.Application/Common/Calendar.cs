using FluentResults;

namespace Takamura.Application.Common;

/// <summary>Today, for everyone, in GMT-6 with no daylight saving (C5, DEC-016).</summary>
public static class Calendar
{
    public static readonly TimeSpan Offset = TimeSpan.FromHours(-6);

    public static DateOnly Today(TimeProvider time) => DateOnly.FromDateTime(time.GetUtcNow().ToOffset(Offset).DateTime);

    public static YearMonth ThisMonth(TimeProvider time) => YearMonth.Of(Today(time));

    /// <summary>A month asked for by year and month together, or <paramref name="now"/> when neither is sent (C5).</summary>
    public static Result<YearMonth> Month(int? year, int? month, YearMonth now) => (year, month) switch
    {
        (null, null) => now,
        ({ } y, { } m) => YearMonth.Create(y, m),
        _ => Result.Fail("Year and month go together"),
    };

    /// <summary>The date of something that already happened: a bill or a pool entry (C5).</summary>
    public static Result<DateOnly> Past(DateOnly? date, DateOnly today)
    {
        if (date is not { } value)
        {
            return Result.Fail("Date is required");
        }

        return InRange(value).Bind(d => d > today ? Result.Fail<DateOnly>("Date must not be in the future") : d);
    }

    /// <summary>A date in the years the application knows (C5).</summary>
    public static Result<DateOnly> InRange(DateOnly date) =>
        YearMonth.IsYear(date.Year) ? date : Result.Fail($"Date must be between {YearMonth.FirstYear} and {YearMonth.LastYear}");
}
