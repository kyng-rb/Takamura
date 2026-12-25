using FluentResults;
using Takamura.Application.Common;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Features.Budgets.Change;
using Takamura.Application.Features.Budgets.Delete;
using Takamura.Application.Features.Budgets.List;
using Takamura.Application.Features.Budgets.Retrieve;
using static Takamura.Application.Tests.TestServices;

namespace Takamura.Application.Tests.Features.Budgets.Change;

// UC-015: PATCH api/budgets/{id} { title?, archived?, healthyRangePercent? } and DELETE api/budgets/{id}, both with If-Match, owner only.
[Collection(SqlServerTests.Name)]
public sealed class ChangeBudgetServiceTests(SqlServerFixture sql)
{
    [Fact]
    public async Task Renames_a_budget_unique_among_the_owners_ignoring_case()
    {
        var (me, budget) = await OwnBudget(sql);
        await TestBudgets.Create(sql, me, "Casa 2028");

        var renamed = await Change(me, new(budget, " Casa 2027 ", null, await Version(budget)));
        var twin = await Change(me, new(budget, "CASA 2028", null, renamed.Value.RowVersion));
        var recased = await Change(me, new(budget, "CASA 2027", null, renamed.Value.RowVersion));

        Assert.Equal(("Casa 2027", BudgetRole.Owner, false), (renamed.Value.Title, renamed.Value.Role, renamed.Value.Archived));
        Assert.Equal("A budget with this title already exists", Assert.Single(twin.Errors).Message);
        Assert.Equal("CASA 2027", recased.Value.Title);
    }

    [Fact]
    public async Task An_archived_budget_can_still_be_renamed_and_unarchived()
    {
        var (me, budget) = await OwnBudget(sql);

        var archived = await Change(me, new(budget, null, true, await Version(budget)));
        var listed = await List(me);
        var renamed = await Change(me, new(budget, "Viejo", null, archived.Value.RowVersion));
        var back = await Change(me, new(budget, null, false, renamed.Value.RowVersion));

        Assert.True(archived.Value.Archived);
        Assert.DoesNotContain(budget, listed);
        Assert.True(renamed.Value.Archived);
        Assert.Equal(("Viejo", false), (back.Value.Title, back.Value.Archived));
        Assert.Contains(budget, await List(me));
    }

    // DEC-025: 2% until the owner changes it; leaving it out keeps it.
    [Fact]
    public async Task The_healthy_range_starts_at_2_percent_and_is_kept_when_left_out()
    {
        var (me, budget) = await OwnBudget(sql);

        var renamed = await Change(me, new(budget, "Casa 2027", null, await Version(budget)));
        var exact = await Change(me, new(budget, null, null, renamed.Value.RowVersion, 0));
        var widest = await Change(me, new(budget, null, null, exact.Value.RowVersion, 100));
        var archived = await Change(me, new(budget, null, true, widest.Value.RowVersion));

        Assert.Equal((2, 0, 100, 100), (renamed.Value.HealthyRangePercent, exact.Value.HealthyRangePercent, widest.Value.HealthyRangePercent, archived.Value.HealthyRangePercent));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(101)]
    public async Task A_healthy_range_out_of_bounds_is_refused_with_every_other_error(int percent)
    {
        var (me, budget) = await OwnBudget(sql);

        var refused = await Change(me, new(budget, " ", null, await Version(budget), percent));

        Assert.Equal(["Title is required", "Healthy range must be between 0 and 100"], refused.Errors.Select(e => e.Message));
    }

    [Fact]
    public async Task Only_the_owner_changes_it_and_with_the_version_read()
    {
        var (me, budget) = await OwnBudget(sql);
        var editor = await TestBudgets.Member(sql, budget, BudgetRole.Editor);

        Assert.Equal("Title is required", Assert.Single((await Change(me, new(budget, " ", null, await Version(budget)))).Errors).Message);
        Assert.Equal("Only the owner can do this", Assert.IsType<ForbiddenError>(Assert.Single((await Change(editor, new(budget, "X", null, await Version(budget)))).Errors)).Message);
        Assert.IsType<NotFoundError>(Assert.Single((await Change(await TestUsers.Create(sql), new(budget, "X", null, await Version(budget)))).Errors));
        Assert.IsType<PreconditionRequiredError>(Assert.Single((await Change(me, new(budget, "X", null, null))).Errors));
        Assert.Equal("Budget was changed by someone else", Assert.Single((await Change(me, new(budget, "X", null, "\"1\""))).Errors).Message);
    }

    [Fact]
    public async Task Deleting_takes_two_steps_and_then_no_member_finds_it()
    {
        var (me, budget) = await OwnBudget(sql);
        var editor = await TestBudgets.Member(sql, budget, BudgetRole.Editor);

        var refused = await Delete(me, budget, await Version(budget));
        var archived = await Change(me, new(budget, null, true, await Version(budget)));
        var deleted = await Delete(me, budget, archived.Value.RowVersion);
        var retrieved = await Run(sql, editor, (db, _, _) => new RetrieveBudgetService(db, TestUsers.SignedIn(editor)).Handle(new RetrieveBudgetInput(budget), CancellationToken.None));

        Assert.Equal("Archive the budget before deleting it", Assert.Single(refused.Errors).Message);
        Assert.True(deleted.IsSuccess);
        Assert.IsType<NotFoundError>(Assert.Single(retrieved.Errors));
    }

    private Task<string> Version(int budgetId) => TestMoney.Version<Budget>(sql, budgetId);

    private async Task<IEnumerable<int>> List(int userId) =>
        (await Run(sql, userId, (db, _, _) => new ListBudgetsService(db, TestUsers.SignedIn(userId)).Handle(new ListBudgetsInput(false), CancellationToken.None))).Value.Select(b => b.Id);

    private Task<Result<BudgetSummary>> Change(int userId, ChangeBudgetInput input) =>
        Run(sql, userId, (db, access, _) => new ChangeBudgetService(db, access, TestUsers.SignedIn(userId)).Handle(input, CancellationToken.None));

    private Task<Result> Delete(int userId, int budgetId, string version) =>
        Run(sql, userId, (db, access, _) => new DeleteBudgetService(db, access).Handle(new DeleteBudgetInput(budgetId, version), CancellationToken.None));
}
