namespace Takamura.Application.Common;

/// <summary>Checks shared by the lists (UC-017, UC-029): pages and date ranges.</summary>
public static class Filters
{
    public const int MaxPageSize = 200;

    public static IEnumerable<string> Page(int page, int pageSize)
    {
        if (page < 1)
        {
            yield return "Page must be greater than 0";
        }

        if (pageSize is < 1 or > MaxPageSize)
        {
            yield return $"Page size must be between 1 and {MaxPageSize}";
        }
    }

    public static IEnumerable<string> DateRange(DateOnly? from, DateOnly? to)
    {
        if (from > to)
        {
            yield return "From must be less than or equal to To";
        }
    }
}
