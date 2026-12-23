using Microsoft.EntityFrameworkCore;
using Takamura.Application.Features.Categories;

namespace Takamura.Application.Tests;

/// <summary>Arranges category trees straight in the database: a category with its subcategories, in order.</summary>
public static class TestCategories
{
    public static async Task<(int Category, int[] SubCategories)> Create(
        SqlServerFixture sql, int userId, int budgetId, string description, int sortOrder, params (string Description, SubCategoryType Type)[] subCategories)
    {
        await using var db = sql.CreateContext(TestUsers.SignedIn(userId));
        var category = Category.Create(budgetId, description, null, sortOrder, subCategories.Select(s => new NewEnvelope(s.Description, s.Type)));
        db.Categories.Add(category);
        await db.SaveChangesAsync();
        return (category.Id, [.. category.SubCategories.OrderBy(s => s.SortOrder).Select(s => s.Id)]);
    }

    public static async Task ArchiveSubCategory(SqlServerFixture sql, int subCategoryId)
    {
        await using var db = sql.CreateContext(new());
        await db.SubCategories.IgnoreQueryFilters().Where(s => s.Id == subCategoryId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.IsArchived, true));
    }
}
