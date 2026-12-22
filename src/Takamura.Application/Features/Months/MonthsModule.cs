using Microsoft.Extensions.DependencyInjection;
using Takamura.Application.Features.Months.Close;
using Takamura.Application.Features.Months.Delete;
using Takamura.Application.Features.Months.Reopen;
using Takamura.Application.Features.Months.Retrieve;
using Takamura.Application.Features.Months.SetBudget;

namespace Takamura.Application.Features.Months;

public static class MonthsModule
{
    public static IServiceCollection AddMonths(this IServiceCollection services)
    {
        services.AddScoped<SetMonthBudgetService>();
        services.AddScoped<RetrieveMonthService>();
        services.AddScoped<CloseMonthService>();
        services.AddScoped<ReopenMonthService>();
        services.AddScoped<DeleteMonthBudgetService>();
        return services;
    }
}
