using FluentResults;
using Takamura.Application.Common;
using Takamura.Application.Features.Categories;
using Takamura.Application.Features.Categories.ChangeSubCategory;
using Takamura.Application.Features.Categories.RetrieveTree;
using static Takamura.Application.Tests.TestServices;

namespace Takamura.Application.Tests.Features.Categories;

// UC-011: PATCH api/subcategories/{subCategoryId} { description?, sortOrder?, type?, archived?, categoryId? } with If-Match.
[Collection(SqlServerTests.Name)]
public sealed class ChangeSubCategoryServiceTests(SqlServerFixture sql)
{
    [Fact]
    public async Task Renames_reorders_and_classifies_a_subcategory()
    {
        var tree = await Tree();

        var changed = (await Change(tree, new(tree.Agua, " Agua potable ", 1, "saving", null, null, await Version(tree.Agua)))).Value;

        Assert.Equal(("Agua potable", 1, SubCategoryType.Saving), (changed.Description, changed.SortOrder, changed.Type));
        Assert.Equal([("Agua potable", 1), ("Luz", 2), ("Gas", 3)], await Subs(tree, tree.Casa));
    }

    [Fact]
    public async Task Moves_a_subcategory_last_into_another_category_of_the_budget()
    {
        var tree = await Tree();
        var (other, _) = await TestCategories.Create(sql, tree.Me, (await OwnBudget(sql)).Budget, "Ajena", 1, ("X", SubCategoryType.Regular));

        var moved = await Change(tree, new(tree.Luz, null, null, null, null, tree.Auto, await Version(tree.Luz)));
        var foreign = await Change(tree, new(tree.Agua, null, null, null, null, other, await Version(tree.Agua)));
        var twin = await Change(tree, new(tree.Agua, "gasolina", null, null, null, tree.Auto, await Version(tree.Agua)));

        Assert.Equal((tree.Luz, 2), (moved.Value.Id, moved.Value.SortOrder));
        Assert.Equal([("Agua", 1), ("Gas", 2)], await Subs(tree, tree.Casa));
        Assert.Equal([("Gasolina", 1), ("Luz", 2)], await Subs(tree, tree.Auto));
        Assert.Equal("Category does not exist", Assert.Single(foreign.Errors).Message);
        Assert.Equal("This category already has a subcategory with this description", Assert.Single(twin.Errors).Message);
    }

    [Fact]
    public async Task Archives_only_an_empty_envelope_and_unarchives_freely()
    {
        var tree = await Tree();
        await TestMoney.PoolEntry(sql, tree.Me, tree.Budget, "2027-01-02", 500m);
        await TestMoney.MonthBudget(sql, tree.Me, tree.Budget, 2027, 3, 25m);
        await TestMoney.Allocation(sql, tree.Me, tree.Budget, tree.Luz, 2027, 3, 25m);
        await TestMoney.Bill(sql, tree.Me, tree.Budget, "2027-03-01", (tree.Luz, 30m));

        var refused = await Change(tree, new(tree.Luz, null, null, null, true, null, await Version(tree.Luz)));
        var archived = await Change(tree, new(tree.Gas, null, null, null, true, null, await Version(tree.Gas)));
        var back = await Change(tree, new(tree.Gas, null, null, null, false, null, archived.Value.RowVersion));

        Assert.Equal("SubCategory Luz still has -$5.00 available; lower its allocations first", Assert.Single(refused.Errors).Message);
        Assert.True(archived.Value.Archived);
        Assert.False(back.Value.Archived);
    }

    [Fact]
    public async Task Returns_every_input_error_together_and_needs_the_version_it_read()
    {
        var tree = await Tree();

        var invalid = await Change(tree, new(tree.Luz, " ", 0, "Other", null, null, await Version(tree.Luz)));

        Assert.Equal(["Description is required", "Sort order must be greater than 0", "Type must be one of: Regular, Saving, SinkingFund"], invalid.Errors.Select(e => e.Message));
        Assert.Equal("SubCategory was changed by someone else", Assert.Single((await Change(tree, new(tree.Luz, "X", null, null, null, null, "\"1\""))).Errors).Message);
        Assert.Equal("SubCategory does not exist", Assert.IsType<NotFoundError>(Assert.Single((await Change(tree with { Me = await TestUsers.Create(sql) }, new(tree.Luz, "X", null, null, null, null, "\"1\""))).Errors)).Message);
    }

    private sealed record Arranged(int Me, int Budget, int Casa, int Auto, int Luz, int Agua, int Gas);

    // Casa (Luz, Agua, Gas), Auto (Gasolina).
    private async Task<Arranged> Tree()
    {
        var (me, budget) = await OwnBudget(sql);
        var (casa, subs) = await TestCategories.Create(sql, me, budget, "Casa", 1, ("Luz", SubCategoryType.Regular), ("Agua", SubCategoryType.Regular), ("Gas", SubCategoryType.Regular));
        var (auto, _) = await TestCategories.Create(sql, me, budget, "Auto", 2, ("Gasolina", SubCategoryType.Regular));
        return new Arranged(me, budget, casa, auto, subs[0], subs[1], subs[2]);
    }

    private Task<string> Version(int subCategoryId) => TestMoney.Version<SubCategory>(sql, subCategoryId);

    private async Task<List<(string, int)>> Subs(Arranged tree, int categoryId)
    {
        var categories = (await Run(sql, tree.Me, (db, access, _) => new RetrieveCategoryTreeService(db, access).Handle(new RetrieveCategoryTreeInput(tree.Budget, true, null), CancellationToken.None))).Value;
        return [.. categories.Single(c => c.Id == categoryId).SubCategories.Select(s => (s.Description, s.SortOrder))];
    }

    private Task<Result<SubCategoryNode>> Change(Arranged tree, ChangeSubCategoryInput input) =>
        Run(sql, tree.Me, (db, access, balances) => new ChangeSubCategoryService(db, access, balances, Today).Handle(input, CancellationToken.None));
}
