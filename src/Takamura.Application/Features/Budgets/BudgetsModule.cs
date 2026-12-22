using Microsoft.Extensions.DependencyInjection;
using Takamura.Application.Features.Budgets.Create;
using Takamura.Application.Features.Budgets.List;
using Takamura.Application.Features.Budgets.Retrieve;

namespace Takamura.Application.Features.Budgets;

public static class BudgetsModule
{
    public static IServiceCollection AddBudgets(this IServiceCollection services)
    {
        services.AddScoped<BudgetAccess>();
        services.AddScoped<CreateBudgetService>();
        services.AddScoped<ListBudgetsService>();
        services.AddScoped<RetrieveBudgetService>();
        return services;
    }
}
