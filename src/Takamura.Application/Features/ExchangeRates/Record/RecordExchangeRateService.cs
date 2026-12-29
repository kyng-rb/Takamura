using FluentResults;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Takamura.Application.Common;
using Takamura.Application.Features.Users;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.ExchangeRates.Record;

public sealed record RecordExchangeRateInput(DateOnly Date, decimal? Rate, string? IfMatch);

public sealed record ExchangeRateOutput(DateOnly Date, decimal Rate, IReadOnlyList<string> Warnings, string RowVersion) : IVersioned;

/// <summary>The rate as saved, and whether it is new (201) or replaced one (200).</summary>
public sealed record SavedExchangeRate(ExchangeRateOutput Rate, bool Created);

/// <summary>
/// UC-007: an admin records the rate for a date, or replaces it with the version read (C10). Every bill in córdobas from that
/// date to the next stored one converts with it from now on (DEC-022); the warnings say how many, and when the rate jumps.
/// </summary>
public sealed class RecordExchangeRateService(TakamuraDbContext db, ICurrentUser currentUser, IOptions<UsersOptions> options, TimeProvider time)
{
    private const decimal Jump = 0.10m;

    public async Task<Result<SavedExchangeRate>> Handle(RecordExchangeRateInput input, CancellationToken cancellationToken)
    {
        var date = ExchangeRateRules.Date(input.Date, Calendar.Today(time));
        var rate = ExchangeRateRules.Rate(input.Rate);
        var valid = Result.Merge(date.ToResult(), rate.ToResult());
        var allowed = valid.IsFailed ? valid : await ExchangeRateRules.Admin(db, currentUser, options, cancellationToken);
        return allowed.IsFailed ? allowed : await Save(input.Date, rate.Value, input.IfMatch, cancellationToken);
    }

    private async Task<Result<SavedExchangeRate>> Save(DateOnly date, decimal rate, string? ifMatch, CancellationToken cancellationToken)
    {
        var stored = await db.ExchangeRates.SingleOrDefaultAsync(r => r.Date == date, cancellationToken);
        var checkedVersion = stored is null ? Result.Ok() : RowVersions.Check(stored.RowVersion, ifMatch, ExchangeRateRules.Messages.Changed);
        if (checkedVersion.IsFailed)
        {
            return checkedVersion;
        }

        var saved = stored ?? db.ExchangeRates.Add(ExchangeRate.Create(date, rate)).Entity;
        saved.Replace(rate);

        // Two admins creating the same date: the unique index lets one in; the other read nothing and is out of date.
        if (!await db.TrySaveUnique(cancellationToken))
        {
            return Result.Fail(new PreconditionFailedError(ExchangeRateRules.Messages.Changed));
        }

        var warnings = await Warnings(date, rate, cancellationToken);
        return new SavedExchangeRate(new ExchangeRateOutput(date, rate, warnings, RowVersions.Format(saved.RowVersion)), stored is null);
    }

    private async Task<List<string>> Warnings(DateOnly date, decimal rate, CancellationToken cancellationToken)
    {
        var previous = await db.ExchangeRates.AsNoTracking().Where(r => r.Date < date).OrderByDescending(r => r.Date).FirstOrDefaultAsync(cancellationToken);
        var bills = await ExchangeRateRules.BillsFrom(db, date, cancellationToken);
        List<string> warnings = [];
        if (previous is not null && Math.Abs(rate - previous.Rate) > previous.Rate * Jump)
        {
            warnings.Add(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"Rate {rate:F4} differs by more than 10% from {previous.Rate:F4} on {previous.Date:yyyy-MM-dd}"));
        }

        if (bills > 0)
        {
            warnings.Add(ExchangeRateRules.Bills(bills, "now uses this rate", "now use this rate"));
        }

        return warnings;
    }
}
