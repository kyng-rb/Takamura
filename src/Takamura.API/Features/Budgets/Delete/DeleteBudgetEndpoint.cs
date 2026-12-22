using Microsoft.AspNetCore.Mvc;
using Takamura.API.Common;
using Takamura.Application.Features.Budgets.Delete;

namespace Takamura.API.Features.Budgets.Delete;

public static class DeleteBudgetEndpoint
{
    public static void Map(RouteGroupBuilder group) =>
        group.MapDelete("{budgetId:int}", async (int budgetId, [FromHeader(Name = EndpointConventions.IfMatch)] string? ifMatch, DeleteBudgetService service, CancellationToken cancellationToken) =>
                (await service.Handle(new DeleteBudgetInput(budgetId, ifMatch), cancellationToken)).ToHttp())
            .WithName("DeleteBudget")
            .WithSummary("Delete one of my archived budgets")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesChangeProblems();
}
