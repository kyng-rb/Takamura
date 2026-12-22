using Takamura.API.Common;
using Takamura.Application.Features.Users.RetrieveMe;

namespace Takamura.API.Features.Users.RetrieveMe;

public static class RetrieveMeEndpoint
{
    public static void Map(RouteGroupBuilder group) =>
        group.MapGet(string.Empty, async (RetrieveMeService service, CancellationToken cancellationToken) =>
                (await service.Handle(cancellationToken)).ToVersioned())
            .WithName("RetrieveMe")
            .WithSummary("Get my profile")
            .Produces<RetrieveMeOutput>();
}
