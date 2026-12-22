using Microsoft.AspNetCore.Mvc;
using Takamura.API.Common;
using Takamura.Application.Features.PoolEntries.Delete;

namespace Takamura.API.Features.PoolEntries.Delete;

public static class DeletePoolEntryEndpoint
{
    public static void Map(RouteGroupBuilder poolEntries) =>
        poolEntries.MapDelete(
                "{poolEntryId:int}",
                async (int poolEntryId, [FromHeader(Name = EndpointConventions.IfMatch)] string? ifMatch, DeletePoolEntryService service, CancellationToken cancellationToken) =>
                    (await service.Handle(new DeletePoolEntryInput(poolEntryId, ifMatch), cancellationToken)).ToHttp())
            .WithName("DeletePoolEntry")
            .WithSummary("Delete a pool entry")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesChangeProblems();
}
