using Microsoft.AspNetCore.Mvc;
using Takamura.API.Common;
using Takamura.Application.Features.ExchangeRates.Delete;
using Takamura.Application.Features.ExchangeRates.List;
using Takamura.Application.Features.ExchangeRates.Record;
using Takamura.Application.Features.ExchangeRates.Resolve;

namespace Takamura.API.Features.ExchangeRates;

public sealed record RecordExchangeRateRequest(decimal? Rate);

/// <summary>The warnings a delete answers with when it leaves bills with no rate (C11).</summary>
public sealed record DeletedExchangeRate(IReadOnlyList<string> Warnings);

/// <summary>UC-007, UC-008: the universal rate, one per date (DEC-017). The actions are one line each, so they share this file.</summary>
public static class ExchangeRatesEndpoints
{
    public static IEndpointRouteBuilder MapExchangeRates(this IEndpointRouteBuilder api)
    {
        var rates = api.MapGroup("exchange-rates").WithTags("ExchangeRates");
        rates.MapGet(string.Empty, async (ListExchangeRatesService service, CancellationToken cancellationToken, DateOnly? from = null, DateOnly? to = null, int page = 1, int pageSize = 50) =>
                (await service.Handle(new ListExchangeRatesInput(from, to, page, pageSize), cancellationToken)).ToHttp())
            .WithName("ListExchangeRates")
            .WithSummary("List the stored exchange rates, newest first")
            .Produces<ExchangeRateList>()
            .ProducesProblem(StatusCodes.Status400BadRequest);
        rates.MapGet("{date}", async (DateOnly date, HttpResponse response, ResolveExchangeRateService service, CancellationToken cancellationToken) =>
            {
                var resolved = await service.Handle(new ResolveExchangeRateInput(date), cancellationToken);
                if (resolved.IsSuccess && resolved.Value.RowVersion is { } version)
                {
                    response.Headers.ETag = $"\"{version}\"";
                }

                return resolved.ToHttp();
            })
            .WithName("ResolveExchangeRate")
            .WithSummary("The rate a bill on this date converts with; the ETag when a rate is stored for exactly this date")
            .Produces<ResolvedExchangeRate>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);
        rates.MapPut("{date}", async (DateOnly date, RecordExchangeRateRequest request, [FromHeader(Name = EndpointConventions.IfMatch)] string? ifMatch, RecordExchangeRateService service, CancellationToken cancellationToken) =>
            {
                var saved = await service.Handle(new RecordExchangeRateInput(date, request.Rate, ifMatch), cancellationToken);
                var rate = saved.Map(s => s.Rate);
                return saved.IsSuccess && saved.Value.Created ? rate.ToCreated(r => $"/api/exchange-rates/{r.Date:yyyy-MM-dd}") : rate.ToVersioned();
            })
            .WithName("RecordExchangeRate")
            .WithSummary("Record the rate for a date (admins), or replace it with If-Match")
            .Produces<ExchangeRateOutput>()
            .Produces<ExchangeRateOutput>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesChangeProblems();
        rates.MapDelete("{date}", async (DateOnly date, [FromHeader(Name = EndpointConventions.IfMatch)] string? ifMatch, DeleteExchangeRateService service, CancellationToken cancellationToken) =>
            {
                var deleted = await service.Handle(new DeleteExchangeRateInput(date, ifMatch), cancellationToken);
                return deleted.IsSuccess && deleted.Value.Count > 0 ? Results.Ok(new DeletedExchangeRate(deleted.Value)) : deleted.ToResult().ToHttp();
            })
            .WithName("DeleteExchangeRate")
            .WithSummary("Delete the rate for a date (admins); 200 with warnings when bills are left with no rate")
            .Produces(StatusCodes.Status204NoContent)
            .Produces<DeletedExchangeRate>()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesChangeProblems();
        return api;
    }
}
