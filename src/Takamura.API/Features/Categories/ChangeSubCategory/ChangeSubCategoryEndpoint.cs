using Microsoft.AspNetCore.Mvc;
using Takamura.API.Common;
using Takamura.Application.Features.Categories;
using Takamura.Application.Features.Categories.ChangeSubCategory;

namespace Takamura.API.Features.Categories.ChangeSubCategory;

public sealed record ChangeSubCategoryRequest(string? Description, int? SortOrder, string? Type, bool? Archived, int? CategoryId, string? Icon);

public static class ChangeSubCategoryEndpoint
{
    public static void Map(RouteGroupBuilder subCategories) =>
        subCategories.MapPatch("{subCategoryId:int}", async (int subCategoryId, ChangeSubCategoryRequest request, [FromHeader(Name = EndpointConventions.IfMatch)] string? ifMatch, ChangeSubCategoryService service, CancellationToken cancellationToken) =>
                (await service.Handle(new ChangeSubCategoryInput(subCategoryId, request.Description, request.SortOrder, request.Type, request.Archived, request.CategoryId, ifMatch, request.Icon), cancellationToken)).ToVersioned())
            .WithName("ChangeSubCategory")
            .WithSummary("Rename, reorder, picture, classify, move, archive or unarchive a subcategory")
            .Produces<SubCategoryNode>()
            .ProducesChangeProblems();
}
