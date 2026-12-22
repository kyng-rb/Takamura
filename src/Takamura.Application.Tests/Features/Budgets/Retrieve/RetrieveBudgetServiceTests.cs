using Takamura.Application.Common;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Features.Budgets.Retrieve;

namespace Takamura.Application.Tests.Features.Budgets.Retrieve;

// UC-014: GET api/budgets/{id} for members, archived or not (C12); 404 for anyone else (C1).
[Collection(SqlServerTests.Name)]
public sealed class RetrieveBudgetServiceTests(SqlServerFixture sql)
{
    [Fact]
    public async Task A_member_reads_the_budget_with_their_role()
    {
        var owner = await TestUsers.Create(sql, displayName: "Luis");
        var me = await TestUsers.Create(sql);
        var budget = await TestBudgets.Create(sql, owner, "Boda");
        await TestBudgets.AddMember(sql, budget, me, BudgetRole.Viewer);

        var read = (await Retrieve(me, budget)).Value;

        Assert.Equal((budget, "Boda", BudgetRole.Viewer, "Luis", false), (read.Id, read.Title, read.Role, read.OwnerDisplayName, read.Archived));
    }

    [Fact]
    public async Task An_archived_budget_can_still_be_read()
    {
        var me = await TestUsers.Create(sql);
        var budget = await TestBudgets.Create(sql, me, "2027");
        await TestBudgets.Archive(sql, budget);

        Assert.True((await Retrieve(me, budget)).Value.Archived);
    }

    [Fact]
    public async Task Someone_who_is_not_a_member_gets_not_found()
    {
        var budget = await TestBudgets.Create(sql, await TestUsers.Create(sql), "Ajeno");

        var result = await Retrieve(await TestUsers.Create(sql), budget);

        var error = Assert.IsType<NotFoundError>(Assert.Single(result.Errors));
        Assert.Equal("Budget does not exist", error.Message);
    }

    [Fact]
    public async Task A_budget_that_does_not_exist_is_not_found()
    {
        var result = await Retrieve(await TestUsers.Create(sql), int.MaxValue);

        Assert.IsType<NotFoundError>(Assert.Single(result.Errors));
    }

    private async Task<FluentResults.Result<BudgetSummary>> Retrieve(int userId, int budgetId)
    {
        var currentUser = TestUsers.SignedIn(userId);
        await using var db = sql.CreateContext(currentUser);
        return await new RetrieveBudgetService(db, currentUser).Handle(new RetrieveBudgetInput(budgetId), CancellationToken.None);
    }
}
