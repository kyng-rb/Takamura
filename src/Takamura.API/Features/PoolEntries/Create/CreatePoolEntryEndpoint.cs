using Takamura.API.Common;
using Takamura.Application.Features.PoolEntries;
using Takamura.Application.Features.PoolEntries.Create;

namespace Takamura.API.Features.PoolEntries.Create;

public sealed record CreatePoolEntryRequest(DateOnly? Date, string? Description, decimal? Amount);

public static class CreatePoolEntryEndpoint
{
    public static void Map(RouteGroupBuilder budgetPoolEntries) =>
        budgetPoolEntries.MapPost(string.Empty, async (int budgetId, CreatePoolEntryRequest request, CreatePoolEntryService service, CancellationToken cancellationToken) =>
                (await service.Handle(new CreatePoolEntryInput(budgetId, request.Date, request.Description, request.Amount), cancellationToken))
                    .ToCreated(entry => $"/api/pool-entries/{entry.Id}"))
            .WithName("CreatePoolEntry")
            .WithSummary("Record money into (positive) or out of (negative) the pool")
            .Produces<PoolEntryOutput>(StatusCodes.Status201Created)
            .ProducesBudgetProblems();
}
