using Takamura.API.Features.Budgets.Change;
using Takamura.API.Features.Budgets.Create;
using Takamura.API.Features.Budgets.Delete;
using Takamura.API.Features.Budgets.List;
using Takamura.API.Features.Budgets.Retrieve;

namespace Takamura.API.Features.Budgets;

public static class BudgetsEndpoints
{
    /// <summary>The budget itself is the record of <c>api/budgets/{budgetId}</c> (DEC-019).</summary>
    public static IEndpointRouteBuilder MapBudgets(this IEndpointRouteBuilder api)
    {
        var budgets = api.MapGroup("budgets").WithTags("Budgets");
        CreateBudgetEndpoint.Map(budgets);
        ListBudgetsEndpoint.Map(budgets);
        RetrieveBudgetEndpoint.Map(budgets);
        ChangeBudgetEndpoint.Map(budgets);
        DeleteBudgetEndpoint.Map(budgets);
        return api;
    }
}
