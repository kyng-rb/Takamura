using Microsoft.AspNetCore.Mvc;
using Takamura.API.Common;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Features.Budgets.Change;

namespace Takamura.API.Features.Budgets.Change;

public sealed record ChangeBudgetRequest(string? Title, bool? Archived);

public static class ChangeBudgetEndpoint
{
    public static void Map(RouteGroupBuilder group) =>
        group.MapPatch("{budgetId:int}", async (int budgetId, ChangeBudgetRequest request, [FromHeader(Name = EndpointConventions.IfMatch)] string? ifMatch, ChangeBudgetService service, CancellationToken cancellationToken) =>
                (await service.Handle(new ChangeBudgetInput(budgetId, request.Title, request.Archived, ifMatch), cancellationToken)).ToVersioned())
            .WithName("ChangeBudget")
            .WithSummary("Rename, archive or unarchive one of my budgets")
            .Produces<BudgetSummary>()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesChangeProblems();
}
