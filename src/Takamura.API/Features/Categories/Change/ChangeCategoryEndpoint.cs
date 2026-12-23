using Microsoft.AspNetCore.Mvc;
using Takamura.API.Common;
using Takamura.Application.Features.Categories;
using Takamura.Application.Features.Categories.Change;

namespace Takamura.API.Features.Categories.Change;

public sealed record ChangeCategoryRequest(string? Description, int? SortOrder, bool? Archived, string? Icon);

public static class ChangeCategoryEndpoint
{
    public static void Map(RouteGroupBuilder categories) =>
        categories.MapPatch("{categoryId:int}", async (int categoryId, ChangeCategoryRequest request, [FromHeader(Name = EndpointConventions.IfMatch)] string? ifMatch, ChangeCategoryService service, CancellationToken cancellationToken) =>
                (await service.Handle(new ChangeCategoryInput(categoryId, request.Description, request.SortOrder, request.Archived, ifMatch, request.Icon), cancellationToken)).ToVersioned())
            .WithName("ChangeCategory")
            .WithSummary("Rename, reorder, picture, archive or unarchive a category")
            .Produces<CategoryNode>()
            .ProducesChangeProblems();
}
