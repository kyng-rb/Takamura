using FluentResults;

namespace Takamura.Application.Common;

/// <summary>User-entered text (NFR-DATA-06): trimmed, required, at most <paramref name="maxLength"/> characters (C8 messages).</summary>
public static class Text
{
    public const int MaxLength = 100;

    public static Result<string> Required(string? value, string field, int maxLength = MaxLength)
    {
        var trimmed = value?.Trim() ?? string.Empty;
        if (trimmed.Length == 0)
        {
            return Result.Fail($"{field} is required");
        }

        return trimmed.Length > maxLength ? Result.Fail($"{field} must be at most {maxLength} characters") : trimmed;
    }
}
