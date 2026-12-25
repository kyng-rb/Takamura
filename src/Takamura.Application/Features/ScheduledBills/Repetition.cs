namespace Takamura.Application.Features.ScheduledBills;

/// <summary>How often a schedule records its bill (UC-030).</summary>
public enum ScheduleFrequency
{
    Once,
    Weekly,
    EveryTwoWeeks,
    Monthly,
    EverySixMonths,
    Yearly,
}

/// <summary>
/// The days a schedule falls on (UC-030). Monthly repeats on <see cref="DayOfMonth"/>; the others are counted from
/// <see cref="StartDate"/>, their first day, so resuming or changing a schedule never moves its rhythm.
/// </summary>
/// <param name="Frequency">How often.</param>
/// <param name="StartDate">No day comes before it.</param>
/// <param name="DayOfMonth">Only when Monthly: 1 to 28, or 0 for the last day of the month.</param>
public sealed record Repetition(ScheduleFrequency Frequency, DateOnly StartDate, int? DayOfMonth)
{
    public const int LastDay = 0;

    public const int MaxDay = 28;

    /// <summary>The first day on or after <paramref name="from"/> that the schedule falls on. One that happens once has no day after its own: it answers a later one, which is past its end.</summary>
    public DateOnly OnOrAfter(DateOnly from)
    {
        var earliest = from > StartDate ? from : StartDate;
        return Frequency switch
        {
            ScheduleFrequency.Weekly => EveryDays(7, earliest),
            ScheduleFrequency.EveryTwoWeeks => EveryDays(14, earliest),
            ScheduleFrequency.Monthly => EveryMonth(earliest),
            ScheduleFrequency.EverySixMonths => EveryMonths(6, earliest),
            ScheduleFrequency.Yearly => EveryMonths(12, earliest),
            _ => earliest,
        };
    }

    private DateOnly EveryDays(int days, DateOnly from)
    {
        var late = (from.DayNumber - StartDate.DayNumber) % days;
        return late == 0 ? from : from.AddDays(days - late);
    }

    private DateOnly EveryMonth(DateOnly from)
    {
        var day = DayIn(from);
        return day >= from ? day : DayIn(from.AddMonths(1));
    }

    private DateOnly DayIn(DateOnly month) =>
        new(month.Year, month.Month, DayOfMonth is > LastDay and { } day ? day : DateTime.DaysInMonth(month.Year, month.Month));

    // Always counted from the start date: one on the 31st falls on the last day of a shorter month and goes back to the 31st after it.
    private DateOnly EveryMonths(int months, DateOnly from)
    {
        var turns = (((from.Year - StartDate.Year) * 12) + from.Month - StartDate.Month) / months;
        var day = StartDate.AddMonths(turns * months);
        return day >= from ? day : StartDate.AddMonths((turns + 1) * months);
    }
}
