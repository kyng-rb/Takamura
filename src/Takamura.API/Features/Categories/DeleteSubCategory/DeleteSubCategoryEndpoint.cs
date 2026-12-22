using Microsoft.AspNetCore.Mvc;
using Takamura.API.Common;
using Takamura.Application.Features.Categories.DeleteSubCategory;

namespace Takamura.API.Features.Categories.DeleteSubCategory;

public static class DeleteSubCategoryEndpoint
{
    public static void Map(RouteGroupBuilder subCategories) =>
        subCategories.MapDelete("{subCategoryId:int}", async (int subCategoryId, [FromHeader(Name = EndpointConventions.IfMatch)] string? ifMatch, DeleteSubCategoryService service, CancellationToken cancellationToken) =>
                (await service.Handle(new DeleteSubCategoryInput(subCategoryId, ifMatch), cancellationToken)).ToHttp())
            .WithName("DeleteSubCategory")
            .WithSummary("Delete a subcategory no money row uses")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesChangeProblems();
}
