using Takamura.API.Common;
using Takamura.Application.Features.Categories;
using Takamura.Application.Features.Categories.RetrieveTree;

namespace Takamura.API.Features.Categories.RetrieveTree;

public static class RetrieveCategoryTreeEndpoint
{
    public static void Map(RouteGroupBuilder budgetCategories) =>
        budgetCategories.MapGet(string.Empty, async (int budgetId, RetrieveCategoryTreeService service, CancellationToken cancellationToken, bool includeArchived = false, string? type = null) =>
                (await service.Handle(new RetrieveCategoryTreeInput(budgetId, includeArchived, type), cancellationToken)).ToHttp())
            .WithName("RetrieveCategoryTree")
            .WithSummary("Get the budget's category tree")
            .Produces<IReadOnlyList<CategoryNode>>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);
}
