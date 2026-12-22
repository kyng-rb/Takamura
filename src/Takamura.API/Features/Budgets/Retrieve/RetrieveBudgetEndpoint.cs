using Takamura.API.Common;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Features.Budgets.Retrieve;

namespace Takamura.API.Features.Budgets.Retrieve;

public static class RetrieveBudgetEndpoint
{
    public static void Map(RouteGroupBuilder group) =>
        group.MapGet("{budgetId:int}", async (int budgetId, RetrieveBudgetService service, CancellationToken cancellationToken) =>
                (await service.Handle(new RetrieveBudgetInput(budgetId), cancellationToken)).ToVersioned())
            .WithName("RetrieveBudget")
            .WithSummary("Get one of my budgets")
            .Produces<BudgetSummary>()
            .ProducesProblem(StatusCodes.Status404NotFound);
}
