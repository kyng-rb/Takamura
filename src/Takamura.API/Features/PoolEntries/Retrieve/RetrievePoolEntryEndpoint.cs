using Takamura.API.Common;
using Takamura.Application.Features.PoolEntries;
using Takamura.Application.Features.PoolEntries.Retrieve;

namespace Takamura.API.Features.PoolEntries.Retrieve;

public static class RetrievePoolEntryEndpoint
{
    public static void Map(RouteGroupBuilder poolEntries) =>
        poolEntries.MapGet("{poolEntryId:int}", async (int poolEntryId, RetrievePoolEntryService service, CancellationToken cancellationToken) =>
                (await service.Handle(new RetrievePoolEntryInput(poolEntryId), cancellationToken)).ToVersioned())
            .WithName("RetrievePoolEntry")
            .WithSummary("Get one pool entry")
            .Produces<PoolEntryOutput>()
            .ProducesProblem(StatusCodes.Status404NotFound);
}
