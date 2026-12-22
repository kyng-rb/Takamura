using FluentResults;
using Takamura.Application.Features.Categories;
using Takamura.Application.Features.Categories.Delete;
using Takamura.Application.Features.Categories.DeleteSubCategory;
using Takamura.Application.Features.Categories.RetrieveTree;
using static Takamura.Application.Tests.TestServices;

namespace Takamura.Application.Tests.Features.Categories;

// UC-011 A4: DELETE api/categories/{categoryId} and DELETE api/subcategories/{subCategoryId}, with If-Match.
[Collection(SqlServerTests.Name)]
public sealed class DeleteCategoriesServiceTests(SqlServerFixture sql)
{
    [Fact]
    public async Task Deletes_a_subcategory_without_records_and_closes_the_gap()
    {
        var tree = await Tree();

        var deleted = await DeleteSub(tree, tree.Luz);

        Assert.True(deleted.IsSuccess);
        Assert.Equal([("Agua", 1), ("Gas", 2)], (await Read(tree)).Single(c => c.Id == tree.Casa).SubCategories.Select(s => (s.Description, s.SortOrder)));
    }

    [Fact]
    public async Task A_subcategory_with_money_rows_is_archived_instead()
    {
        var tree = await Tree();
        await TestMoney.Bill(sql, tree.Me, tree.Budget, "2027-02-01", (tree.Agua, 5m));

        Assert.Equal("SubCategory Agua has records; archive it instead", Assert.Single((await DeleteSub(tree, tree.Agua)).Errors).Message);
    }

    [Fact]
    public async Task Deletes_a_category_with_its_subcategories_only_when_none_has_records()
    {
        var tree = await Tree();
        await TestMoney.PoolEntry(sql, tree.Me, tree.Budget, "2027-01-02", 500m);
        await TestMoney.MonthBudget(sql, tree.Me, tree.Budget, 2027, 2, 10m);
        await TestMoney.Allocation(sql, tree.Me, tree.Budget, tree.Luz, 2027, 2, 10m);
        await TestMoney.Bill(sql, tree.Me, tree.Budget, "2027-02-01", (tree.Gas, 5m));

        var refused = await Delete(tree, tree.Casa);
        var deleted = await Delete(tree, tree.Auto);

        Assert.Equal(["SubCategory Luz has records; archive it instead", "SubCategory Gas has records; archive it instead"], refused.Errors.Select(e => e.Message));
        Assert.True(deleted.IsSuccess);
        Assert.Equal([("Casa", 1), ("Ahorro", 2)], (await Read(tree)).Select(c => (c.Description, c.SortOrder)));
    }

    [Fact]
    public async Task Needs_the_version_it_read()
    {
        var tree = await Tree();

        var stale = await Run(sql, tree.Me, (db, access, _) => new DeleteCategoryService(db, access).Handle(new DeleteCategoryInput(tree.Auto, "\"1\""), CancellationToken.None));

        Assert.Equal("Category was changed by someone else", Assert.Single(stale.Errors).Message);
    }

    private sealed record Arranged(int Me, int Budget, int Casa, int Auto, int Luz, int Agua, int Gas);

    // Casa (Luz, Agua, Gas), Auto (Gasolina), Ahorro (Navidad).
    private async Task<Arranged> Tree()
    {
        var (me, budget) = await OwnBudget(sql);
        var (casa, subs) = await TestCategories.Create(sql, me, budget, "Casa", 1, ("Luz", SubCategoryType.Regular), ("Agua", SubCategoryType.Regular), ("Gas", SubCategoryType.Regular));
        var (auto, _) = await TestCategories.Create(sql, me, budget, "Auto", 2, ("Gasolina", SubCategoryType.Regular));
        await TestCategories.Create(sql, me, budget, "Ahorro", 3, ("Navidad", SubCategoryType.SinkingFund));
        return new Arranged(me, budget, casa, auto, subs[0], subs[1], subs[2]);
    }

    private async Task<IReadOnlyList<CategoryNode>> Read(Arranged tree) =>
        (await Run(sql, tree.Me, (db, access, _) => new RetrieveCategoryTreeService(db, access).Handle(new RetrieveCategoryTreeInput(tree.Budget, true, null), CancellationToken.None))).Value;

    private async Task<Result> Delete(Arranged tree, int categoryId)
    {
        var version = await TestMoney.Version<Category>(sql, categoryId);
        return await Run(sql, tree.Me, (db, access, _) => new DeleteCategoryService(db, access).Handle(new DeleteCategoryInput(categoryId, version), CancellationToken.None));
    }

    private async Task<Result> DeleteSub(Arranged tree, int subCategoryId)
    {
        var version = await TestMoney.Version<SubCategory>(sql, subCategoryId);
        return await Run(sql, tree.Me, (db, access, _) => new DeleteSubCategoryService(db, access).Handle(new DeleteSubCategoryInput(subCategoryId, version), CancellationToken.None));
    }
}
