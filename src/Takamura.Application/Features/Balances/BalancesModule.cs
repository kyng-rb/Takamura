using Microsoft.Extensions.DependencyInjection;
using Takamura.Application.Features.Balances.Retrieve;

namespace Takamura.Application.Features.Balances;

public static class BalancesModule
{
    public static IServiceCollection AddBalances(this IServiceCollection services)
    {
        services.AddScoped<BalanceCalculator>();
        services.AddScoped<RetrieveBalancesService>();
        return services;
    }
}
