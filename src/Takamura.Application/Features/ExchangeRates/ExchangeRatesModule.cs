using Microsoft.Extensions.DependencyInjection;
using Takamura.Application.Features.ExchangeRates.Delete;
using Takamura.Application.Features.ExchangeRates.List;
using Takamura.Application.Features.ExchangeRates.Resolve;
using Takamura.Application.Features.ExchangeRates.Record;

namespace Takamura.Application.Features.ExchangeRates;

public static class ExchangeRatesModule
{
    public static IServiceCollection AddExchangeRates(this IServiceCollection services)
    {
        services.AddScoped<RecordExchangeRateService>();
        services.AddScoped<DeleteExchangeRateService>();
        services.AddScoped<ListExchangeRatesService>();
        services.AddScoped<ResolveExchangeRateService>();
        return services;
    }
}
