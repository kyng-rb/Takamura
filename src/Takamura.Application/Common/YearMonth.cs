using FluentResults;

namespace Takamura.Application.Common;

/// <summary>A month of the calendar (C5, DEC-005): years 2000 to 2100, printed "2027-02" as messages show it.</summary>
public readonly record struct YearMonth(int Year, int Month) : IComparable<YearMonth>
{
    public const int FirstYear = 2000;
    public const int LastYear = 2100;

    public DateOnly FirstDay => new(Year, Month, 1);

    public DateOnly LastDay => FirstDay.AddMonths(1).AddDays(-1);

    private int Index => (Year * 12) + Month - 1;

    public static bool operator <(YearMonth left, YearMonth right) => left.CompareTo(right) < 0;

    public static bool operator >(YearMonth left, YearMonth right) => left.CompareTo(right) > 0;

    public static bool operator <=(YearMonth left, YearMonth right) => left.CompareTo(right) <= 0;

    public static bool operator >=(YearMonth left, YearMonth right) => left.CompareTo(right) >= 0;

    /// <summary>Checks a month that came from outside; both errors together when both parts are wrong (C8).</summary>
    public static Result<YearMonth> Create(int year, int month)
    {
        var errors = new List<string>();
        if (Math.Clamp(month, 1, 12) != month)
        {
            errors.Add("Month must be between 1 and 12");
        }

        if (!IsYear(year))
        {
            errors.Add($"Year must be between {FirstYear} and {LastYear}");
        }

        return errors.Count == 0 ? new YearMonth(year, month) : Result.Fail(errors);
    }

    public static bool IsYear(int year) => Math.Clamp(year, FirstYear, LastYear) == year;

    public static YearMonth Of(DateOnly date) => new(date.Year, date.Month);

    public YearMonth Next() => FromIndex(Index + 1);

    public YearMonth Previous() => FromIndex(Index - 1);

    public int CompareTo(YearMonth other) => Index.CompareTo(other.Index);

    public override string ToString() => $"{Year:D4}-{Month:D2}";

    private static YearMonth FromIndex(int index) => new(index / 12, (index % 12) + 1);
}
