using System.Text.RegularExpressions;
using FluentResults;

namespace Takamura.Application.Features.Categories;

/// <summary>
/// The key of the picture a client shows next to a category or subcategory (DEC-023), like <c>shopping-cart</c>. Which keys
/// have a picture is the client's business: here it only has to look like a key.
/// </summary>
internal static partial class Icons
{
    public const int MaxLength = 50;

    /// <summary>Trimmed and in lowercase; blank is no icon.</summary>
    public static Result<string?> Parse(string? icon)
    {
        var key = icon?.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(key))
        {
            return Result.Ok<string?>(null);
        }

        if (key.Length > MaxLength)
        {
            return Result.Fail($"Icon must be at most {MaxLength} characters");
        }

        return Key().IsMatch(key) ? Result.Ok<string?>(key) : Result.Fail("Icon must be lowercase letters, digits and single hyphens, like shopping-cart");
    }

    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$", RegexOptions.CultureInvariant)]
    private static partial Regex Key();
}
