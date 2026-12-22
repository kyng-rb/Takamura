using System.Globalization;
using FluentResults;

namespace Takamura.Application.Common;

/// <summary>Dollar amounts (C2, C4): two decimal places, rounded half away from zero, shown as messages show them.</summary>
public static class Money
{
    public const int Decimals = 2;

    /// <summary>"$1,150.00", "-$50.00": the format every message uses.</summary>
    public static string Format(decimal amount) =>
        (amount < 0 ? "-" : string.Empty) + "$" + Math.Abs(amount).ToString("N2", CultureInfo.InvariantCulture);

    /// <summary>True when the amount fits in cents, so it can be stored as it was sent.</summary>
    public static bool HasCents(decimal amount) => decimal.Round(amount, Decimals) == amount;

    /// <summary>
    /// An amount that came from outside (C8): present, allowed by <paramref name="isAllowed"/> (else "Amount {rule}"), and in cents.
    /// <paramref name="where"/> names the item or line ("on line 3"); <paramref name="field"/> names the amount when it is not just "Amount".
    /// </summary>
    public static Result<decimal> Amount(decimal? amount, Func<decimal, bool> isAllowed, string rule, string where = "", string field = "Amount")
    {
        if (amount is not { } value)
        {
            return Result.Fail($"{field} is required{where}");
        }

        if (!isAllowed(value))
        {
            return Result.Fail($"{field} {rule}{where}");
        }

        return HasCents(value) ? value : Result.Fail($"{field} can have at most {Decimals} decimal places{where}");
    }

    /// <summary>The one rounding rule (C4, NFR-DATA-02).</summary>
    public static decimal Round(decimal amount) => Math.Round(amount, Decimals, MidpointRounding.AwayFromZero);
}
