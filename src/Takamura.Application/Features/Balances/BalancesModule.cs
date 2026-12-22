using Microsoft.Extensions.DependencyInjection;
using Takamura.Application.Features.Balances.CashBalance;
using Takamura.Application.Features.Balances.Monthly;
using Takamura.Application.Features.Balances.Retrieve;
using Takamura.Application.Features.Balances.YearToDate;

namespace Takamura.Application.Features.Balances;

public static class BalancesModule
{
    public static IServiceCollection AddBalances(this IServiceCollection services)
    {
        services.AddScoped<BalanceCalculator>();
        services.AddScoped<RetrieveBalancesService>();
        services.AddScoped<RetrieveYearToDateService>();
        services.AddScoped<RetrieveMonthlySpendingService>();
        services.AddScoped<RetrieveCashBalanceService>();
        return services;
    }
}
