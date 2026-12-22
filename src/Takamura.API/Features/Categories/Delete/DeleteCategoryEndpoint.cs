using Microsoft.AspNetCore.Mvc;
using Takamura.API.Common;
using Takamura.Application.Features.Categories.Delete;

namespace Takamura.API.Features.Categories.Delete;

public static class DeleteCategoryEndpoint
{
    public static void Map(RouteGroupBuilder categories) =>
        categories.MapDelete("{categoryId:int}", async (int categoryId, [FromHeader(Name = EndpointConventions.IfMatch)] string? ifMatch, DeleteCategoryService service, CancellationToken cancellationToken) =>
                (await service.Handle(new DeleteCategoryInput(categoryId, ifMatch), cancellationToken)).ToHttp())
            .WithName("DeleteCategory")
            .WithSummary("Delete a category and its subcategories when no money row uses them")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesChangeProblems();
}
