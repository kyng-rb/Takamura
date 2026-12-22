using Takamura.API.Common;
using Takamura.Application.Features.Balances.Retrieve;

namespace Takamura.API.Features.Balances;

/// <summary>UC-031: envelope balances under their budget (DEC-019).</summary>
public static class BalancesEndpoints
{
    public static IEndpointRouteBuilder MapBalances(this IEndpointRouteBuilder api)
    {
        api.MapGroup("budgets/{budgetId:int}/balances").WithTags("Balances")
            .MapGet(string.Empty, async (int budgetId, RetrieveBalancesService service, CancellationToken cancellationToken, int? year = null, int? month = null, bool overspentOnly = false) =>
                (await service.Handle(new RetrieveBalancesInput(budgetId, year, month, overspentOnly), cancellationToken)).ToHttp())
            .WithName("RetrieveBalances")
            .WithSummary("Get every envelope's carried in, assigned, spent and available by month")
            .Produces<BalanceReport>()
            .ProducesBudgetProblems();
        return api;
    }
}
