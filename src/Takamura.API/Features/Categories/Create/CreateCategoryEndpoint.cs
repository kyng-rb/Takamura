using Takamura.API.Common;
using Takamura.Application.Features.Categories.Create;

namespace Takamura.API.Features.Categories.Create;

public sealed record CreateCategoryRequest(string? Description, IReadOnlyList<NewSubCategory>? SubCategories, string? Icon);

public static class CreateCategoryEndpoint
{
    public static void Map(RouteGroupBuilder budgetCategories) =>
        budgetCategories.MapPost(string.Empty, async (int budgetId, CreateCategoryRequest request, CreateCategoryService service, CancellationToken cancellationToken) =>
                (await service.Handle(new CreateCategoryInput(budgetId, request.Description, request.SubCategories, request.Icon), cancellationToken))
                    .ToCreated(_ => $"/api/budgets/{budgetId}/categories"))
            .WithName("CreateCategory")
            .WithSummary("Create a category with its subcategories")
            .Produces<CreateCategoryOutput>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);
}
