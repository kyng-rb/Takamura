using Takamura.Application.Common;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Features.Categories;
using Takamura.Application.Features.Categories.AddSubCategory;

namespace Takamura.Application.Tests.Features.Categories.AddSubCategory;

// UC-009: POST api/categories/{categoryId}/subcategories { description, type? }.
[Collection(SqlServerTests.Name)]
public sealed class AddSubCategoryServiceTests(SqlServerFixture sql)
{
    [Fact]
    public async Task Adds_the_subcategory_last_in_its_category()
    {
        var (me, _, category, _) = await Tree();

        var added = (await Add(me, category, " Internet ", "Saving")).Value;

        Assert.Equal(("Internet", SubCategoryType.Saving), (added.Description, added.Type));
        await using var db = sql.CreateContext(TestUsers.SignedIn(me));
        Assert.Equal(3, db.SubCategories.Single(s => s.Id == added.Id).SortOrder);
    }

    [Fact]
    public async Task The_type_is_regular_unless_given()
    {
        var (me, _, category, _) = await Tree();

        Assert.Equal(SubCategoryType.Regular, (await Add(me, category, "Internet", null)).Value.Type);
    }

    [Theory]
    [InlineData(" ", null, "Description is required")]
    [InlineData("Internet", "Outcome", "Type must be one of: Regular, Saving, SinkingFund")]
    public async Task Rejects_an_invalid_subcategory(string description, string? type, string error)
    {
        var (me, _, category, _) = await Tree();

        Assert.Equal(error, Assert.Single((await Add(me, category, description, type)).Errors).Message);
    }

    [Fact]
    public async Task A_category_cannot_have_two_subcategories_with_the_same_description()
    {
        var (me, _, category, _) = await Tree();

        var result = await Add(me, category, "LUZ", null);

        Assert.Equal("This category already has a subcategory with this description", Assert.Single(result.Errors).Message);
    }

    [Fact]
    public async Task An_archived_twin_is_unarchived_instead_of_duplicated()
    {
        var (me, _, category, subs) = await Tree();
        await TestCategories.ArchiveSubCategory(sql, subs[0]);

        var result = await Add(me, category, "luz", null);

        Assert.Equal("This category already has an archived subcategory Luz; unarchive it instead", Assert.Single(result.Errors).Message);
    }

    [Fact]
    public async Task A_category_of_someone_elses_budget_does_not_exist()
    {
        var (_, budget, category, _) = await Tree();

        var result = await Add(await TestUsers.Create(sql), category, "Internet", null);

        Assert.Equal("Category does not exist", Assert.IsType<NotFoundError>(Assert.Single(result.Errors)).Message);
    }

    [Fact]
    public async Task A_viewer_cannot_add_subcategories()
    {
        var (_, budget, category, _) = await Tree();
        var viewer = await TestUsers.Create(sql);
        await TestBudgets.AddMember(sql, budget, viewer, BudgetRole.Viewer);

        Assert.IsType<ForbiddenError>(Assert.Single((await Add(viewer, category, "Internet", null)).Errors));
    }

    private async Task<(int Me, int Budget, int Category, int[] SubCategories)> Tree()
    {
        var me = await TestUsers.Create(sql);
        var budget = await TestBudgets.Create(sql, me, "Casa");
        var (category, subs) = await TestCategories.Create(sql, me, budget, "Servicios", 1, ("Luz", SubCategoryType.Regular), ("Agua", SubCategoryType.Regular));
        return (me, budget, category, subs);
    }

    private async Task<FluentResults.Result<SubCategorySummary>> Add(int userId, int categoryId, string? description, string? type)
    {
        var currentUser = TestUsers.SignedIn(userId);
        await using var db = sql.CreateContext(currentUser);
        return await new AddSubCategoryService(db, new BudgetAccess(db, currentUser))
            .Handle(new AddSubCategoryInput(categoryId, description, type), CancellationToken.None);
    }
}
