using Takamura.API.Features.Categories.AddSubCategory;
using Takamura.API.Features.Categories.Change;
using Takamura.API.Features.Categories.ChangeSubCategory;
using Takamura.API.Features.Categories.Create;
using Takamura.API.Features.Categories.Delete;
using Takamura.API.Features.Categories.DeleteSubCategory;
using Takamura.API.Features.Categories.RetrieveTree;

namespace Takamura.API.Features.Categories;

public static class CategoriesEndpoints
{
    /// <summary>The tree under its budget, and a category or subcategory by its own id (DEC-019).</summary>
    public static IEndpointRouteBuilder MapCategories(this IEndpointRouteBuilder api)
    {
        var budgetCategories = api.MapGroup("budgets/{budgetId:int}/categories").WithTags("Categories");
        CreateCategoryEndpoint.Map(budgetCategories);
        RetrieveCategoryTreeEndpoint.Map(budgetCategories);

        var categories = api.MapGroup("categories").WithTags("Categories");
        AddSubCategoryEndpoint.Map(categories);
        ChangeCategoryEndpoint.Map(categories);
        DeleteCategoryEndpoint.Map(categories);

        var subCategories = api.MapGroup("subcategories").WithTags("Categories");
        ChangeSubCategoryEndpoint.Map(subCategories);
        DeleteSubCategoryEndpoint.Map(subCategories);
        return api;
    }
}
