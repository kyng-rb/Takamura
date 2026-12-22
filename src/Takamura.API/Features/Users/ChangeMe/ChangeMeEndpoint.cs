using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Takamura.API.Common;
using Takamura.Application.Features.Users.ChangeMe;
using Takamura.Application.Features.Users.RetrieveMe;

namespace Takamura.API.Features.Users.ChangeMe;

public static class ChangeMeEndpoint
{
    public static void Map(RouteGroupBuilder group) =>
        group.MapPatch(string.Empty, async (JsonElement body, [FromHeader(Name = EndpointConventions.IfMatch)] string? ifMatch, ChangeMeService service, CancellationToken cancellationToken) =>
                {
                    // The body is read as JSON so that "displayName": null (an error) differs from leaving it out (kept), as UC-002 asks.
                    var sent = Field(body, "displayName");
                    var input = new ChangeMeInput(sent is not null, sent is { ValueKind: JsonValueKind.String } value ? value.GetString() : null, ifMatch);
                    return (await service.Handle(input, cancellationToken)).ToVersioned();
                })
            .WithName("ChangeMe")
            .WithSummary("Change my display name")
            .Produces<RetrieveMeOutput>()
            .ProducesChangeProblems();

    private static JsonElement? Field(JsonElement body, string name) =>
        body.ValueKind == JsonValueKind.Object
            ? body.EnumerateObject().Where(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)).Select(p => (JsonElement?)p.Value).FirstOrDefault()
            : null;
}
