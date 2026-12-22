using Microsoft.Extensions.DependencyInjection;
using Takamura.Application.Features.Categories.AddSubCategory;
using Takamura.Application.Features.Categories.Change;
using Takamura.Application.Features.Categories.ChangeSubCategory;
using Takamura.Application.Features.Categories.Create;
using Takamura.Application.Features.Categories.Delete;
using Takamura.Application.Features.Categories.DeleteSubCategory;
using Takamura.Application.Features.Categories.RetrieveTree;

namespace Takamura.Application.Features.Categories;

public static class CategoriesModule
{
    public static IServiceCollection AddCategories(this IServiceCollection services)
    {
        services.AddScoped<CreateCategoryService>();
        services.AddScoped<AddSubCategoryService>();
        services.AddScoped<RetrieveCategoryTreeService>();
        services.AddScoped<ChangeCategoryService>();
        services.AddScoped<ChangeSubCategoryService>();
        services.AddScoped<DeleteCategoryService>();
        services.AddScoped<DeleteSubCategoryService>();
        return services;
    }
}
