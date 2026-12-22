using FluentResults;
using Takamura.Application.Common;

namespace Takamura.Application.Features.Bills;

/// <summary>Checks a bill's actions share (UC-025, UC-026, UC-029).</summary>
public static class BillFields
{
    public const int QuantityDecimals = 3;

    /// <summary>No currency means dollars; otherwise USD or NIO, ignoring case (C2, DEC-016).</summary>
    public static Result<Currency> Currency(string? currency, string field = "Currency") =>
        currency is null ? Bills.Currency.USD
        : Enum.TryParse<Currency>(currency.Trim(), ignoreCase: true, out var parsed) && Enum.IsDefined(parsed) && !int.TryParse(currency, out _)
            ? parsed
            : Result.Fail($"{field} must be USD or NIO");

    /// <summary>Optional text: trimmed, blank is none, at most 100 characters.</summary>
    public static Result<string?> Optional(string? text, string where)
    {
        var trimmed = string.IsNullOrWhiteSpace(text) ? null : text.Trim();
        return trimmed?.Length > Text.MaxLength ? Result.Fail($"Description must be at most {Text.MaxLength} characters{where}") : trimmed;
    }

    /// <summary>Informational quantity (UC-025): positive with at most 3 decimals.</summary>
    public static Result<decimal?> Quantity(decimal? quantity, string where)
    {
        if (quantity is not { } value)
        {
            return Result.Ok<decimal?>(null);
        }

        if (value <= 0)
        {
            return Result.Fail($"Quantity must be greater than 0{where}");
        }

        return decimal.Round(value, QuantityDecimals) == value ? value : Result.Fail($"Quantity can have at most {QuantityDecimals} decimal places{where}");
    }
}
