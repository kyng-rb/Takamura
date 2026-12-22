using Microsoft.AspNetCore.Mvc;
using Takamura.API.Common;
using Takamura.Application.Features.PoolEntries;
using Takamura.Application.Features.PoolEntries.Change;

namespace Takamura.API.Features.PoolEntries.Change;

public sealed record ChangePoolEntryRequest(DateOnly? Date, string? Description, decimal? Amount);

public static class ChangePoolEntryEndpoint
{
    public static void Map(RouteGroupBuilder poolEntries) =>
        poolEntries.MapPatch(
                "{poolEntryId:int}",
                async (int poolEntryId, ChangePoolEntryRequest request, [FromHeader(Name = EndpointConventions.IfMatch)] string? ifMatch, ChangePoolEntryService service, CancellationToken cancellationToken) =>
                    (await service.Handle(new ChangePoolEntryInput(poolEntryId, request.Date, request.Description, request.Amount, ifMatch), cancellationToken)).ToVersioned())
            .WithName("ChangePoolEntry")
            .WithSummary("Correct a pool entry; fields left out keep their value")
            .Produces<PoolEntryOutput>()
            .ProducesChangeProblems();
}
