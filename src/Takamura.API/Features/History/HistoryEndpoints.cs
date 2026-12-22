using Takamura.API.Common;
using Takamura.Application.Features.History.Retrieve;

namespace Takamura.API.Features.History;

/// <summary>UC-041: a budget's change history.</summary>
public static class HistoryEndpoints
{
    public static IEndpointRouteBuilder MapHistory(this IEndpointRouteBuilder api)
    {
        api.MapGet(
                "budgets/{budgetId:int}/history",
                async (int budgetId, RetrieveHistoryService service, CancellationToken cancellationToken, string? entity = null, int? entityId = null, DateOnly? from = null, DateOnly? to = null, int? userId = null, int page = 1, int pageSize = 50) =>
                    (await service.Handle(new RetrieveHistoryInput(budgetId, entity, entityId, from, to, userId, page, pageSize), cancellationToken)).ToHttp())
            .WithTags("History")
            .WithName("RetrieveHistory")
            .WithSummary("Who created, changed or deleted what in a budget, newest first")
            .Produces<HistoryPage>()
            .ProducesBudgetProblems();
        return api;
    }
}
