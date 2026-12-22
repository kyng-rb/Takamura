using Takamura.API.Common;
using Takamura.Application.Features.PoolEntries.List;

namespace Takamura.API.Features.PoolEntries.List;

public static class ListPoolEntriesEndpoint
{
    public static void Map(RouteGroupBuilder budgetPoolEntries) =>
        budgetPoolEntries.MapGet(
                string.Empty,
                async (int budgetId, ListPoolEntriesService service, CancellationToken cancellationToken, DateOnly? from = null, DateOnly? to = null, string? direction = null, int page = 1, int pageSize = 50) =>
                    (await service.Handle(new ListPoolEntriesInput(budgetId, from, to, direction, page, pageSize), cancellationToken)).ToHttp())
            .WithName("ListPoolEntries")
            .WithSummary("List the budget's pool entries, newest first")
            .Produces<PoolEntryList>()
            .ProducesBudgetProblems();
}
