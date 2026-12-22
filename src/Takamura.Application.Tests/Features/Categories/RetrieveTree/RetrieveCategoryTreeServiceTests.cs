using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Features.Categories;
using Takamura.Application.Features.Categories.RetrieveTree;

namespace Takamura.Application.Tests.Features.Categories.RetrieveTree;

// UC-010: GET api/budgets/{id}/categories?includeArchived=false&type, for any member.
[Collection(SqlServerTests.Name)]
public sealed class RetrieveCategoryTreeServiceTests(SqlServerFixture sql)
{
    [Fact]
    public async Task Returns_categories_and_subcategories_by_order_then_description()
    {
        var (viewer, budget, tree) = await Tree();

        var categories = (await Retrieve(viewer, budget)).Value;

        Assert.Equal(["Servicios", "Ahorro"], categories.Select(c => c.Description));
        Assert.Equal(["Agua", "Luz"], categories[0].SubCategories.Select(s => s.Description));
        Assert.Equal((tree.Servicios, 1, false), (categories[0].Id, categories[0].SortOrder, categories[0].Archived));
        Assert.Equal((SubCategoryType.SinkingFund, 2), (categories[1].SubCategories[1].Type, categories[1].SubCategories[1].SortOrder));
        Assert.All(categories.SelectMany(c => c.SubCategories), s => Assert.False(string.IsNullOrEmpty(s.RowVersion)));
    }

    [Fact]
    public async Task Archived_subcategories_and_categories_with_only_archived_ones_are_hidden_unless_asked_for()
    {
        var (viewer, budget, tree) = await Tree();
        await TestCategories.ArchiveSubCategory(sql, tree.Luz);
        await TestCategories.ArchiveSubCategory(sql, tree.Agua);
        await TestCategories.ArchiveSubCategory(sql, tree.Emergencia);

        var visible = (await Retrieve(viewer, budget)).Value;
        var all = (await Retrieve(viewer, budget, includeArchived: true)).Value;

        var ahorro = Assert.Single(visible);
        Assert.Equal(("Ahorro", "Navidad"), (ahorro.Description, Assert.Single(ahorro.SubCategories).Description));
        Assert.Equal([(true, 2), (false, 2)], all.Select(c => (c.Archived, c.SubCategories.Count)));
        Assert.True(all[0].SubCategories.All(s => s.Archived));
    }

    [Fact]
    public async Task A_type_keeps_only_its_subcategories_and_drops_categories_left_empty()
    {
        var (viewer, budget, _) = await Tree();

        var funds = (await Retrieve(viewer, budget, type: "SINKINGFUND")).Value;

        var ahorro = Assert.Single(funds);
        Assert.Equal(["Navidad"], ahorro.SubCategories.Select(s => s.Description));
    }

    [Fact]
    public async Task An_unknown_type_is_rejected()
    {
        var (viewer, budget, _) = await Tree();

        Assert.Equal("Type must be one of: Regular, Saving, SinkingFund", Assert.Single((await Retrieve(viewer, budget, type: "Income")).Errors).Message);
    }

    [Fact]
    public async Task Someone_who_is_not_a_member_gets_not_found()
    {
        var (_, budget, _) = await Tree();

        Assert.IsType<NotFoundError>(Assert.Single((await Retrieve(await TestUsers.Create(sql), budget)).Errors));
    }

    private sealed record Ids(int Servicios, int Luz, int Agua, int Emergencia);

    private async Task<(int Viewer, int Budget, Ids Tree)> Tree()
    {
        var owner = await TestUsers.Create(sql);
        var budget = await TestBudgets.Create(sql, owner, "Casa");
        var viewer = await TestUsers.Create(sql);
        await TestBudgets.AddMember(sql, budget, viewer, BudgetRole.Viewer);
        await TestCategories.Create(sql, owner, budget, "Ahorro", 2, ("Fondo de emergencia", SubCategoryType.Saving), ("Navidad", SubCategoryType.SinkingFund));
        var (servicios, subs) = await TestCategories.Create(sql, owner, budget, "Servicios", 1, ("Luz", SubCategoryType.Regular), ("Agua", SubCategoryType.Regular));
        await using var db = sql.CreateContext(TestUsers.SignedIn(owner));
        var emergencia = db.SubCategories.Single(s => s.Category.BudgetId == budget && s.Description == "Fondo de emergencia").Id;
        // Agua shares Luz's order, so description breaks the tie.
        await db.SubCategories.Where(s => s.Id == subs[1]).ExecuteUpdateAsync(s => s.SetProperty(x => x.SortOrder, 1));
        return (viewer, budget, new Ids(servicios, subs[0], subs[1], emergencia));
    }

    private async Task<FluentResults.Result<IReadOnlyList<CategoryNode>>> Retrieve(int userId, int budgetId, bool includeArchived = false, string? type = null)
    {
        var currentUser = TestUsers.SignedIn(userId);
        await using var db = sql.CreateContext(currentUser);
        return await new RetrieveCategoryTreeService(db, new BudgetAccess(db, currentUser))
            .Handle(new RetrieveCategoryTreeInput(budgetId, includeArchived, type), CancellationToken.None);
    }
}
