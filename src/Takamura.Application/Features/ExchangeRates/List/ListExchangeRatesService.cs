using FluentResults;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.ExchangeRates.List;

public sealed record ListExchangeRatesInput(DateOnly? From = null, DateOnly? To = null, int Page = 1, int PageSize = 50);

public sealed record ExchangeRateItem(DateOnly Date, decimal Rate, string RowVersion);

public sealed record ExchangeRateList(IReadOnlyList<ExchangeRateItem> Items, int Page, int PageSize, int TotalCount);

/// <summary>UC-008: the stored rates, newest first, for any signed-in user.</summary>
public sealed class ListExchangeRatesService(TakamuraDbContext db)
{
    public async Task<Result<ExchangeRateList>> Handle(ListExchangeRatesInput input, CancellationToken cancellationToken)
    {
        var errors = Filters.DateRange(input.From, input.To).Concat(Filters.Page(input.Page, input.PageSize)).ToList();
        if (errors.Count > 0)
        {
            return Result.Fail(errors);
        }

        var rates = db.ExchangeRates.AsNoTracking()
            .WhereIf(input.From is not null, r => r.Date >= input.From)
            .WhereIf(input.To is not null, r => r.Date <= input.To);
        var count = await rates.CountAsync(cancellationToken);
        var page = await rates.OrderByDescending(r => r.Date).Skip((input.Page - 1) * input.PageSize).Take(input.PageSize)
            .Select(r => new { r.Date, r.Rate, r.RowVersion }).ToListAsync(cancellationToken);
        return new ExchangeRateList([.. page.Select(r => new ExchangeRateItem(r.Date, r.Rate, RowVersions.Format(r.RowVersion)))], input.Page, input.PageSize, count);
    }
}
