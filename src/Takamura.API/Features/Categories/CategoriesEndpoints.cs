using Takamura.API.Features.Categories.AddSubCategory;
using Takamura.API.Features.Categories.Create;
using Takamura.API.Features.Categories.RetrieveTree;

namespace Takamura.API.Features.Categories;

public static class CategoriesEndpoints
{
    /// <summary>The tree under its budget, and a category by its own id (DEC-019).</summary>
    public static IEndpointRouteBuilder MapCategories(this IEndpointRouteBuilder api)
    {
        var budgetCategories = api.MapGroup("budgets/{budgetId:int}/categories").WithTags("Categories");
        CreateCategoryEndpoint.Map(budgetCategories);
        RetrieveCategoryTreeEndpoint.Map(budgetCategories);

        var categories = api.MapGroup("categories").WithTags("Categories");
        AddSubCategoryEndpoint.Map(categories);
        return api;
    }
}
