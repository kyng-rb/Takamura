using FluentResults;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Takamura.Application.Common;
using Takamura.Application.Features.Bills;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Features.Users;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.ExchangeRates;

/// <summary>What recording, correcting and deleting a rate share (UC-007): who may, what a rate is, and what it changes.</summary>
internal static class ExchangeRateRules
{
    public static readonly RowMessages Messages = new("Exchange rate does not exist", "Exchange rate was changed by someone else");

    /// <summary>DEC-017: admins are configuration (<c>Auth:AdminEmails</c>), matched with the caller's email ignoring case.</summary>
    public static async Task<Result> Admin(TakamuraDbContext db, ICurrentUser currentUser, IOptions<UsersOptions> options, CancellationToken cancellationToken)
    {
        var email = await db.Users.Where(u => u.Id == currentUser.Id).Select(u => u.Email).SingleAsync(cancellationToken);
        return options.Value.AdminEmails.Any(admin => string.Equals(admin.Trim(), email, StringComparison.OrdinalIgnoreCase))
            ? Result.Ok()
            : Result.Fail(new ForbiddenError("Only an admin can change exchange rates"));
    }

    /// <summary>Up to the end of next year: the central bank announces a whole year ahead (UC-007).</summary>
    public static Result<DateOnly> Date(DateOnly date, DateOnly today)
    {
        var last = new DateOnly(today.Year + 1, 12, 31);
        return Calendar.InRange(date).Bind(d => d > last ? Result.Fail<DateOnly>($"Date must not be after {last:yyyy-MM-dd}") : d);
    }

    /// <summary>Córdobas per dollar: greater than 0, at most 4 decimals (DEC-017).</summary>
    public static Result<decimal> Rate(decimal? rate)
    {
        if (rate is not { } value)
        {
            return Result.Fail("Rate is required");
        }

        if (value <= 0)
        {
            return Result.Fail("Rate must be greater than 0");
        }

        return decimal.Round(value, ExchangeRate.Decimals) == value ? value : Result.Fail($"Rate can have at most {ExchangeRate.Decimals} decimal places");
    }

    /// <summary>
    /// How many bills in córdobas, in every budget, convert with the rate stored for <paramref name="date"/>: those dated from it up to the
    /// next stored date (DEC-022). Only the count leaves this method.
    /// </summary>
    public static async Task<int> BillsFrom(TakamuraDbContext db, DateOnly date, CancellationToken cancellationToken)
    {
        var next = await db.ExchangeRates.Where(r => r.Date > date).OrderBy(r => r.Date).Select(r => (DateOnly?)r.Date).FirstOrDefaultAsync(cancellationToken);
        return await db.Bills.IgnoreQueryFilters([TakamuraDbContext.MembershipFilter])
            .CountAsync(b => b.Currency == Currency.NIO && b.Date >= date && (next == null || b.Date < next), cancellationToken);
    }

    public static string Bills(int count, string singular, string plural) =>
        count == 1 ? $"1 bill in córdobas {singular}" : $"{count} bills in córdobas {plural}";
}
