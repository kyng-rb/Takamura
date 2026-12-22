using Microsoft.Extensions.DependencyInjection;
using Takamura.Application.Features.Categories.AddSubCategory;
using Takamura.Application.Features.Categories.Create;
using Takamura.Application.Features.Categories.RetrieveTree;

namespace Takamura.Application.Features.Categories;

public static class CategoriesModule
{
    public static IServiceCollection AddCategories(this IServiceCollection services)
    {
        services.AddScoped<CreateCategoryService>();
        services.AddScoped<AddSubCategoryService>();
        services.AddScoped<RetrieveCategoryTreeService>();
        return services;
    }
}
