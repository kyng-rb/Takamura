using Microsoft.EntityFrameworkCore;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Features.Budgets.Create;
using Takamura.Application.Features.Categories;

namespace Takamura.Application.Tests.Features.Budgets.Create;

// UC-013: POST api/budgets { title } creates a budget the caller owns, in USD (DEC-016).
[Collection(SqlServerTests.Name)]
public sealed class CreateBudgetServiceTests(SqlServerFixture sql)
{
    [Fact]
    public async Task Creates_a_budget_the_caller_owns()
    {
        var me = await TestUsers.Create(sql);

        var budget = (await Create(me, "  Casa 2027  ")).Value;

        Assert.Equal(("Casa 2027", BudgetRole.Owner, false), (budget.Title, budget.Role, budget.Archived));
        await using var db = sql.CreateContext(TestUsers.SignedIn(me));
        var stored = await db.Budgets.Include(b => b.Members).SingleAsync(b => b.Id == budget.Id);
        Assert.Equal(me, stored.OwnerUserId);
        Assert.Equal(budget.RowVersion, stored.RowVersion.ToString(System.Globalization.CultureInfo.InvariantCulture));
        var member = Assert.Single(stored.Members);
        Assert.Equal((me, BudgetRole.Owner), (member.UserId, member.Role));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task A_title_is_required(string? title)
    {
        var result = await Create(await TestUsers.Create(sql), title);

        Assert.Equal("Title is required", Assert.Single(result.Errors).Message);
    }

    [Fact]
    public async Task A_title_has_at_most_100_characters_after_trimming()
    {
        var me = await TestUsers.Create(sql);

        var longest = await Create(me, $"  {new string('a', 100)}  ");
        var tooLong = await Create(me, new string('b', 101));

        Assert.True(longest.IsSuccess);
        Assert.Equal("Title must be at most 100 characters", Assert.Single(tooLong.Errors).Message);
    }

    [Fact]
    public async Task An_owner_cannot_have_two_budgets_with_the_same_title_ignoring_case()
    {
        var me = await TestUsers.Create(sql);
        await Create(me, "Casa");

        var result = await Create(me, "CASA");

        Assert.Equal("A budget with this title already exists", Assert.Single(result.Errors).Message);
    }

    [Fact]
    public async Task Two_users_may_both_call_a_budget_the_same()
    {
        await Create(await TestUsers.Create(sql), "Casa");

        var result = await Create(await TestUsers.Create(sql), "Casa");

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task The_title_of_a_deleted_budget_can_be_used_again()
    {
        var me = await TestUsers.Create(sql);
        await TestBudgets.Delete(sql, (await Create(me, "Casa")).Value.Id);

        var result = await Create(me, "Casa");

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task Simultaneous_creates_with_one_title_make_one_budget()
    {
        var me = await TestUsers.Create(sql);

        var results = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => Create(me, "Casa")));

        Assert.Single(results, r => r.IsSuccess);
        Assert.All(results.Where(r => r.IsFailed), r => Assert.Equal("A budget with this title already exists", Assert.Single(r.Errors).Message));
    }

    [Fact]
    public async Task Copies_the_active_categories_of_another_budget_with_their_types_and_order()
    {
        var me = await TestUsers.Create(sql);
        var source = await TestBudgets.Create(sql, me, "2027");
        var (_, servicios) = await TestCategories.Create(sql, me, source, "Servicios", 1, ("Luz", SubCategoryType.Regular), ("Cable", SubCategoryType.Regular), ("Agua", SubCategoryType.Regular));
        var (_, viejos) = await TestCategories.Create(sql, me, source, "Viejos", 2, ("Revista", SubCategoryType.Regular));
        await TestCategories.Create(sql, me, source, "Ahorro", 3, ("Navidad", SubCategoryType.SinkingFund));
        await TestCategories.ArchiveSubCategory(sql, servicios[1]);
        await TestCategories.ArchiveSubCategory(sql, viejos[0]);
        await TestBudgets.Archive(sql, source);

        var created = await Create(me, "2028", copyFrom: source);

        await using var db = sql.CreateContext(TestUsers.SignedIn(me));
        var tree = db.Categories.Where(c => c.BudgetId == created.Value.Id).OrderBy(c => c.SortOrder)
            .Select(c => new { c.Description, Subs = c.SubCategories.OrderBy(s => s.SortOrder).Select(s => s.Description + ":" + s.Type).ToList() })
            .ToList();
        Assert.Equal(["Servicios", "Ahorro"], tree.Select(c => c.Description));
        Assert.Equal(["Luz:Regular", "Agua:Regular"], tree[0].Subs);
        Assert.Equal(["Navidad:SinkingFund"], tree[1].Subs);
    }

    [Fact]
    public async Task A_budget_to_copy_from_must_be_one_of_mine()
    {
        var other = await TestBudgets.Create(sql, await TestUsers.Create(sql), "Ajeno");

        var result = await Create(await TestUsers.Create(sql), "2028", copyFrom: other);

        Assert.Equal("Budget to copy from does not exist", Assert.Single(result.Errors).Message);
    }

    private async Task<FluentResults.Result<CreateBudgetOutput>> Create(int userId, string? title, int? copyFrom = null)
    {
        var currentUser = TestUsers.SignedIn(userId);
        await using var db = sql.CreateContext(currentUser);
        return await new CreateBudgetService(db, currentUser).Handle(new CreateBudgetInput(title, copyFrom), CancellationToken.None);
    }
}
