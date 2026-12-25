using FluentResults;
using Takamura.Application.Common;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Features.Categories;
using Takamura.Application.Features.Categories.Change;
using Takamura.Application.Features.Categories.RetrieveTree;
using static Takamura.Application.Tests.TestServices;

namespace Takamura.Application.Tests.Features.Categories;

// UC-011: PATCH api/categories/{categoryId} { description?, sortOrder?, archived? } with If-Match.
[Collection(SqlServerTests.Name)]
public sealed class ChangeCategoryServiceTests(SqlServerFixture sql)
{
    [Fact]
    public async Task Renames_and_moves_a_category_keeping_its_siblings_numbered()
    {
        var tree = await Tree();

        var changed = (await Change(tree, new(tree.Ahorro, " Metas ", 1, null, await Version(tree.Ahorro)))).Value;

        Assert.Equal(("Metas", 1, false), (changed.Description, changed.SortOrder, changed.Archived));
        Assert.Equal([("Metas", 1), ("Casa", 2), ("Auto", 3)], (await Read(tree)).Select(c => (c.Description, c.SortOrder)));
    }

    [Fact]
    public async Task An_allocation_in_an_earlier_month_of_a_later_year_also_stops_archiving()
    {
        var tree = await Tree();
        await TestMoney.Month(sql, tree.Me, tree.Budget, 2028, 1, (tree.Agua, 10m));

        var refused = await Change(tree, new(tree.Casa, null, null, true, await Version(tree.Casa)));

        Assert.Equal("SubCategory Agua has allocations after 2027-03; remove them first", Assert.Single(refused.Errors).Message);
    }

    [Fact]
    public async Task Archives_every_subcategory_or_none_naming_each_one_that_cannot()
    {
        var tree = await Tree();
        await TestMoney.Month(sql, tree.Me, tree.Budget, 2027, 3, (tree.Luz, 25m));
        await TestMoney.Month(sql, tree.Me, tree.Budget, 2027, 4, (tree.Agua, 10m));

        var refused = await Change(tree, new(tree.Casa, null, null, true, await Version(tree.Casa)));
        var auto = await Change(tree, new(tree.Auto, null, null, true, await Version(tree.Auto)));
        var back = await Change(tree, new(tree.Auto, null, null, false, auto.Value.RowVersion));

        Assert.Equal(
            ["SubCategory Luz still has $25.00 available; lower its allocations first", "SubCategory Agua has allocations after 2027-03; remove them first"],
            refused.Errors.Select(e => e.Message));
        Assert.All((await Read(tree)).Single(c => c.Id == tree.Casa).SubCategories, s => Assert.False(s.Archived));
        Assert.True(auto.Value.Archived);
        Assert.All(auto.Value.SubCategories, s => Assert.True(s.Archived));
        Assert.All(back.Value.SubCategories, s => Assert.False(s.Archived));
    }

    [Fact]
    public async Task Returns_every_input_error_together_and_refuses_a_twin()
    {
        var tree = await Tree();

        var invalid = await Change(tree, new(tree.Casa, " ", 0, null, await Version(tree.Casa)));
        var twin = await Change(tree, new(tree.Casa, "auto", null, null, await Version(tree.Casa)));

        Assert.Equal(["Description is required", "Sort order must be greater than 0"], invalid.Errors.Select(e => e.Message));
        Assert.Equal("A category with this description already exists", Assert.Single(twin.Errors).Message);
    }

    [Fact]
    public async Task Needs_the_version_it_read_and_an_editor()
    {
        var tree = await Tree();
        var viewer = await TestBudgets.Member(sql, tree.Budget, BudgetRole.Viewer);

        Assert.IsType<PreconditionRequiredError>(Assert.Single((await Change(tree, new(tree.Casa, "X", null, null, null))).Errors));
        Assert.Equal("Category was changed by someone else", Assert.Single((await Change(tree, new(tree.Casa, "X", null, null, "\"1\""))).Errors).Message);
        Assert.Equal("Category does not exist", Assert.IsType<NotFoundError>(Assert.Single((await Change(tree, new(int.MaxValue, "X", null, null, "\"1\""))).Errors)).Message);
        Assert.IsType<ForbiddenError>(Assert.Single((await Change(tree with { Me = viewer }, new(tree.Casa, "X", null, null, await Version(tree.Casa)))).Errors));
    }

    private sealed record Arranged(int Me, int Budget, int Casa, int Auto, int Ahorro, int Luz, int Agua);

    // Casa (Luz, Agua), Auto (Gasolina), Ahorro (Navidad), in that order.
    private async Task<Arranged> Tree()
    {
        var (me, budget) = await OwnBudget(sql);
        var (casa, subs) = await TestCategories.Create(sql, me, budget, "Casa", 1, ("Luz", SubCategoryType.Regular), ("Agua", SubCategoryType.Regular));
        var (auto, _) = await TestCategories.Create(sql, me, budget, "Auto", 2, ("Gasolina", SubCategoryType.Regular));
        var (ahorro, _) = await TestCategories.Create(sql, me, budget, "Ahorro", 3, ("Navidad", SubCategoryType.SinkingFund));
        return new Arranged(me, budget, casa, auto, ahorro, subs[0], subs[1]);
    }

    private Task<string> Version(int categoryId) => TestMoney.Version<Category>(sql, categoryId);

    private async Task<IReadOnlyList<CategoryNode>> Read(Arranged tree) =>
        (await Run(sql, tree.Me, (db, access, _) => new RetrieveCategoryTreeService(db, access).Handle(new RetrieveCategoryTreeInput(tree.Budget, true, null), CancellationToken.None))).Value;

    private Task<Result<CategoryNode>> Change(Arranged tree, ChangeCategoryInput input) =>
        Run(sql, tree.Me, (db, access, balances) => new ChangeCategoryService(db, access, balances, Today).Handle(input, CancellationToken.None));
}
