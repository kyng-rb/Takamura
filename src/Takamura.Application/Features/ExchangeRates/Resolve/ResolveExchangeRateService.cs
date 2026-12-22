using System.Text.Json.Serialization;
using FluentResults;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.ExchangeRates.Resolve;

public sealed record ResolveExchangeRateInput(DateOnly Date);

/// <summary>The rate in force on a date; <see cref="RowVersion"/> only when one is stored for exactly that date (the ETag UC-007 needs).</summary>
public sealed record ResolvedExchangeRate(DateOnly RequestedDate, DateOnly RateDate, decimal Rate, bool Stale, [property: JsonIgnore] string? RowVersion);

/// <summary>UC-008: which rate a bill on this date converts with, the same lookup every conversion uses (<see cref="RateTable"/>).</summary>
public sealed class ResolveExchangeRateService(TakamuraDbContext db)
{
    public async Task<Result<ResolvedExchangeRate>> Handle(ResolveExchangeRateInput input, CancellationToken cancellationToken)
    {
        if (!YearMonth.IsYear(input.Date.Year))
        {
            return Result.Fail($"Date must be between {YearMonth.FirstYear} and {YearMonth.LastYear}");
        }

        var rate = (await ExchangeRateResolver.Table(db, cancellationToken)).Find(input.Date);
        if (rate is null)
        {
            return Result.Fail(new NotFoundError(RateTable.Missing(input.Date)));
        }

        var version = rate.Date == input.Date
            ? RowVersions.Format(await db.ExchangeRates.Where(r => r.Date == rate.Date).Select(r => r.RowVersion).SingleAsync(cancellationToken))
            : null;
        return new ResolvedExchangeRate(input.Date, rate.Date, rate.Rate, rate.IsStaleOn(input.Date), version);
    }
}
