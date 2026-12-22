using Takamura.API.Common;
using Takamura.Application.Features.Budgets.Create;

namespace Takamura.API.Features.Budgets.Create;

public static class CreateBudgetEndpoint
{
    public static void Map(RouteGroupBuilder group) =>
        group.MapPost(string.Empty, async (CreateBudgetInput input, CreateBudgetService service, CancellationToken cancellationToken) =>
                (await service.Handle(input, cancellationToken)).ToCreated(budget => $"/api/budgets/{budget.Id}"))
            .WithName("CreateBudget")
            .WithSummary("Create a budget I own")
            .Produces<CreateBudgetOutput>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest);
}
