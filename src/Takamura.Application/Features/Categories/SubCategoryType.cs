using FluentResults;

namespace Takamura.Application.Features.Categories;

/// <summary>What an envelope is for (UC-012, DEC-018). An allocation's type is read from here, never stored.</summary>
public enum SubCategoryType
{
    Regular,
    Saving,
    SinkingFund,
}

public static class SubCategoryTypes
{
    /// <summary>UC-012: names only, ignoring case; no type means Regular.</summary>
    public static Result<SubCategoryType> Parse(string? type) =>
        type is null ? SubCategoryType.Regular : ParseRequired(type);

    /// <summary>A filter or a change, where leaving it out is handled by the caller.</summary>
    public static Result<SubCategoryType> ParseRequired(string type)
    {
        var name = Enum.GetNames<SubCategoryType>().FirstOrDefault(n => string.Equals(n, type.Trim(), StringComparison.OrdinalIgnoreCase));
        return name is null
            ? Result.Fail($"Type must be one of: {string.Join(", ", Enum.GetNames<SubCategoryType>())}")
            : Enum.Parse<SubCategoryType>(name);
    }
}
