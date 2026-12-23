using Takamura.API.Common;
using Takamura.Application.Features.Categories;
using Takamura.Application.Features.Categories.AddSubCategory;

namespace Takamura.API.Features.Categories.AddSubCategory;

public sealed record AddSubCategoryRequest(string? Description, string? Type, string? Icon);

public static class AddSubCategoryEndpoint
{
    public static void Map(RouteGroupBuilder categories) =>
        categories.MapPost("{categoryId:int}/subcategories", async (int categoryId, AddSubCategoryRequest request, AddSubCategoryService service, CancellationToken cancellationToken) =>
                (await service.Handle(new AddSubCategoryInput(categoryId, request.Description, request.Type, request.Icon), cancellationToken))
                    .ToCreated(_ => $"/api/categories/{categoryId}/subcategories"))
            .WithName("AddSubCategory")
            .WithSummary("Add a subcategory to a category")
            .Produces<SubCategorySummary>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);
}
