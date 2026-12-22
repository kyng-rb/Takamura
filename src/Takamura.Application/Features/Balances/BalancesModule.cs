using Microsoft.Extensions.DependencyInjection;

namespace Takamura.Application.Features.Balances;

public static class BalancesModule
{
    public static IServiceCollection AddBalances(this IServiceCollection services)
    {
        services.AddScoped<BalanceCalculator>();
        return services;
    }
}
