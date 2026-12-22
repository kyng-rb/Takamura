using FluentResults;
using Takamura.Application.Common;

namespace Takamura.Application.Features.PoolEntries;

/// <summary>A pool entry as its actions return it (UC-017), in dollars (C3).</summary>
public sealed record PoolEntryOutput(int Id, DateOnly Date, string Description, decimal Amount, string Currency, string RowVersion) : IVersioned
{
    internal static PoolEntryOutput From(PoolEntry entry) =>
        new(entry.Id, entry.Date, entry.Description, entry.Amount, "USD", RowVersions.Format(entry.RowVersion));
}

/// <summary>The fields of a pool entry, checked the same way when recorded (UC-017) and when corrected (UC-018).</summary>
internal static class PoolEntryFields
{
    public const string Missing = "Pool entry does not exist";

    public static readonly Budgets.RowMessages Messages = new(Missing, "Pool entry was changed by someone else");

    public static Result<(DateOnly Date, string Description, decimal Amount)> Validate(DateOnly? date, string? description, decimal? amount, DateOnly today)
    {
        var validDate = Calendar.Past(date, today);
        var validDescription = Text.Required(description, "Description");
        var validAmount = Money.Amount(amount, a => a != 0, "must not be 0");
        var all = Result.Merge(validDate.ToResult(), validDescription.ToResult(), validAmount.ToResult());
        return all.IsFailed ? all : (validDate.Value, validDescription.Value, validAmount.Value);
    }
}
