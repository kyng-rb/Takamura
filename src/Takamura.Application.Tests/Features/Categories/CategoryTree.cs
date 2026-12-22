using Takamura.Application.Features.Categories;
using static Takamura.Application.Tests.TestServices;

namespace Takamura.Application.Tests.Features.Categories;

/// <summary>Casa (Luz, Agua, Gas) and Auto (Gasolina), in that order, in a budget of its own.</summary>
internal sealed record CategoryTree(int Me, int Budget, int Casa, int Auto, int Luz, int Agua, int Gas)
{
    public static async Task<CategoryTree> Arrange(SqlServerFixture sql)
    {
        var (me, budget) = await OwnBudget(sql);
        var (casa, subs) = await TestCategories.Create(sql, me, budget, "Casa", 1, ("Luz", SubCategoryType.Regular), ("Agua", SubCategoryType.Regular), ("Gas", SubCategoryType.Regular));
        var (auto, _) = await TestCategories.Create(sql, me, budget, "Auto", 2, ("Gasolina", SubCategoryType.Regular));
        return new CategoryTree(me, budget, casa, auto, subs[0], subs[1], subs[2]);
    }
}
