using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Features.Categories;
using Takamura.Application.Features.Categories.Create;

namespace Takamura.Application.Tests.Features.Categories.Create;

// UC-009: POST api/budgets/{id}/categories { description, subCategories: [{ description, type? }] }.
[Collection(SqlServerTests.Name)]
public sealed class CreateCategoryServiceTests(SqlServerFixture sql)
{
    [Fact]
    public async Task Creates_the_category_with_its_subcategories_in_order_and_last_in_the_budget()
    {
        var (me, budget) = await OwnBudget();
        await TestCategories.Create(sql, me, budget, "Casa", 1, ("Luz", SubCategoryType.Regular));

        var created = (await Create(me, budget, " Ahorros ", ("Fondo de emergencia", null), (" Navidad ", "sinkingfund"))).Value;

        Assert.Equal(
            [("Fondo de emergencia", SubCategoryType.Regular), ("Navidad", SubCategoryType.SinkingFund)],
            created.SubCategories.Select(s => (s.Description, s.Type)));
        await using var db = sql.CreateContext(TestUsers.SignedIn(me));
        var stored = await db.Categories.Include(c => c.SubCategories).SingleAsync(c => c.Id == created.Id);
        Assert.Equal(("Ahorros", 2), (stored.Description, stored.SortOrder));
        Assert.Equal([1, 2], stored.SubCategories.OrderBy(s => s.Description).Select(s => s.SortOrder));
        Assert.All(stored.SubCategories, s => Assert.False(s.IsArchived));
        Assert.Equal(RowVersions.Format(stored.RowVersion), created.RowVersion);
    }

    public static TheoryData<string?, (string?, string?)[]?, string> InvalidRequests => new()
    {
        { null, [("Luz", null)], "Description is required" },
        { new string('a', 101), [("Luz", null)], "Description must be at most 100 characters" },
        { "Casa", null, "A category needs at least 1 subcategory" },
        { "Casa", [], "A category needs at least 1 subcategory" },
        { "Casa", [.. Enumerable.Range(1, 51).Select(i => ((string?)$"Sub {i}", (string?)null))], "A category can have at most 50 subcategories in one request" },
        { "Casa", [(" ", null)], "SubCategory description is required" },
        { "Casa", [(new string('b', 101), null)], "SubCategory description must be at most 100 characters" },
        { "Casa", [("Luz", "Income")], "Type must be one of: Regular, Saving, SinkingFund" },
        { "Casa", [("Luz", "1")], "Type must be one of: Regular, Saving, SinkingFund" },
        { "Casa", [("Luz", null), (" LUZ ", null)], "SubCategory descriptions must be unique" },
    };

    [Theory]
    [MemberData(nameof(InvalidRequests))]
    public async Task Rejects_an_invalid_request(string? description, (string?, string?)[]? subCategories, string error)
    {
        var (me, budget) = await OwnBudget();

        var result = await Create(me, budget, description, subCategories);

        Assert.Equal(error, Assert.Single(result.Errors).Message);
    }

    [Fact]
    public async Task Fifty_subcategories_are_allowed()
    {
        var (me, budget) = await OwnBudget();

        var result = await Create(me, budget, "Casa", [.. Enumerable.Range(1, 50).Select(i => ((string?)$"Sub {i}", (string?)null))]);

        Assert.Equal(50, result.Value.SubCategories.Count);
    }

    [Fact]
    public async Task A_budget_cannot_have_two_categories_with_the_same_description()
    {
        var (me, budget) = await OwnBudget();
        await Create(me, budget, "Casa", ("Luz", null));

        var result = await Create(me, budget, "casa", ("Agua", null));

        Assert.Equal("A category with this description already exists", Assert.Single(result.Errors).Message);
    }

    [Fact]
    public async Task A_viewer_cannot_create_categories()
    {
        var (_, budget) = await OwnBudget();
        var viewer = await TestUsers.Create(sql);
        await TestBudgets.AddMember(sql, budget, viewer, BudgetRole.Viewer);

        var result = await Create(viewer, budget, "Casa", ("Luz", null));

        Assert.IsType<ForbiddenError>(Assert.Single(result.Errors));
    }

    [Fact]
    public async Task Someone_elses_budget_does_not_exist()
    {
        var (_, budget) = await OwnBudget();

        var result = await Create(await TestUsers.Create(sql), budget, "Casa", ("Luz", null));

        Assert.IsType<NotFoundError>(Assert.Single(result.Errors));
    }

    private async Task<(int Me, int Budget)> OwnBudget()
    {
        var me = await TestUsers.Create(sql);
        return (me, await TestBudgets.Create(sql, me, "Casa"));
    }

    private async Task<FluentResults.Result<CreateCategoryOutput>> Create(
        int userId, int budgetId, string? description, params (string? Description, string? Type)[]? subCategories)
    {
        var currentUser = TestUsers.SignedIn(userId);
        await using var db = sql.CreateContext(currentUser);
        var input = new CreateCategoryInput(budgetId, description, subCategories?.Select(s => new NewSubCategory(s.Description, s.Type)).ToList());
        return await new CreateCategoryService(db, new BudgetAccess(db, currentUser)).Handle(input, CancellationToken.None);
    }
}
