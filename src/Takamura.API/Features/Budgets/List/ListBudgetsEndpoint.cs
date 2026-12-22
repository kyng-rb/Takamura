using Takamura.API.Common;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Features.Budgets.List;

namespace Takamura.API.Features.Budgets.List;

public static class ListBudgetsEndpoint
{
    public static void Map(RouteGroupBuilder group) =>
        group.MapGet(string.Empty, async (ListBudgetsService service, CancellationToken cancellationToken, bool includeArchived = false) =>
                (await service.Handle(new ListBudgetsInput(includeArchived), cancellationToken)).ToHttp())
            .WithName("ListBudgets")
            .WithSummary("List the budgets I am a member of")
            .Produces<IReadOnlyList<BudgetSummary>>();
}
