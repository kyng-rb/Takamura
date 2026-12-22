using FluentResults;

namespace Takamura.Application.Common;

/// <summary>An enum value that came from outside as its name, ignoring case and spaces around it (C8).</summary>
public static class EnumNames
{
    public static Result<T> Parse<T>(string? value, string field)
        where T : struct, Enum
    {
        var name = Enum.GetNames<T>().FirstOrDefault(n => string.Equals(n, value?.Trim(), StringComparison.OrdinalIgnoreCase));
        return name is null ? Result.Fail($"{field} must be one of: {string.Join(", ", Enum.GetNames<T>())}") : Enum.Parse<T>(name);
    }
}
