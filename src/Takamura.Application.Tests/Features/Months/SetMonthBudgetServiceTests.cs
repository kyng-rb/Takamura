using FluentResults;
using Takamura.Application.Common;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Features.Categories;
using Takamura.Application.Features.Months;
using Takamura.Application.Features.Months.SetBudget;
using static Takamura.Application.Tests.TestServices;

namespace Takamura.Application.Tests.Features.Months;

// UC-042: PUT api/budgets/{id}/months { year, month, amount }, only with money already in the pool (C14, DEC-012).
[Collection(SqlServerTests.Name)]
public sealed class SetMonthBudgetServiceTests(SqlServerFixture sql)
{
    [Fact]
    public async Task Creates_the_month_budget_from_the_pool()
    {
        var (me, budget) = await OwnBudget(sql);
        await TestMoney.PoolEntry(sql, me, budget, "2027-01-10", 1500m);

        var plan = (await Set(me, budget, 2027, 2, 1200m)).Value;

        Assert.True(plan.Created);
        Assert.Equal((2027, 2, 1200m, MonthStatus.Open, 0m, 1200m), (plan.Year, plan.Month, plan.Amount, plan.State, plan.Allocated, plan.LeftToAssign));
        Assert.Equal((300m, 300m, "USD"), (plan.CanRaiseBy, plan.PoolBalance, plan.Currency));
        Assert.Null(plan.ClosedAt);
    }

    [Fact]
    public async Task Replaces_it_with_its_version_and_the_same_amount_changes_nothing()
    {
        var (me, budget) = await OwnBudget(sql);
        await TestMoney.PoolEntry(sql, me, budget, "2027-01-10", 1500m);
        var first = (await Set(me, budget, 2027, 2, 1200m)).Value;

        var lowered = (await Set(me, budget, 2027, 2, 1000m, first.RowVersion)).Value;
        var again = (await Set(me, budget, 2027, 2, 1000m, lowered.RowVersion)).Value;

        Assert.False(lowered.Created);
        Assert.Equal((first.MonthBudgetId, 1000m, 500m), (lowered.MonthBudgetId, lowered.Amount, lowered.PoolBalance));
        Assert.Equal(lowered.RowVersion, again.RowVersion);
    }

    [Fact]
    public async Task Replacing_needs_the_version_it_read()
    {
        var (me, budget) = await OwnBudget(sql);
        await TestMoney.PoolEntry(sql, me, budget, "2027-01-10", 1500m);
        await Set(me, budget, 2027, 2, 1200m);

        Assert.IsType<PreconditionRequiredError>(Assert.Single((await Set(me, budget, 2027, 2, 1000m)).Errors));
        Assert.Equal("Month budget was changed by someone else", Assert.Single((await Set(me, budget, 2027, 2, 1000m, "1")).Errors).Message);
    }

    [Theory]
    [InlineData(2027, 13, "1", "Month must be between 1 and 12")]
    [InlineData(1999, 2, "1", "Year must be between 2000 and 2100")]
    [InlineData(2027, 2, "0", "Amount must be greater than 0")]
    [InlineData(2027, 2, "1.001", "Amount can have at most 2 decimal places")]
    public async Task Rejects_an_invalid_month_budget(int year, int month, string amount, string error)
    {
        var (me, budget) = await OwnBudget(sql);

        var result = await Set(me, budget, year, month, decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture));

        Assert.Equal(error, Assert.Single(result.Errors).Message);
    }

    [Fact]
    public async Task Takes_only_what_the_pool_and_later_months_leave()
    {
        var (me, budget) = await OwnBudget(sql);
        await TestMoney.PoolEntry(sql, me, budget, "2027-01-10", 1500m);
        await TestMoney.MonthBudget(sql, me, budget, 2027, 3, 300m);

        var result = await Set(me, budget, 2027, 2, 1250m);

        Assert.Equal("Pool for 2027-03 would be -$50.00; this month can take at most $1,200.00", Assert.Single(result.Errors).Message);
    }

    [Fact]
    public async Task Cannot_go_below_what_is_assigned_nor_change_a_closed_month()
    {
        var (me, budget) = await OwnBudget(sql);
        var (_, subs) = await TestCategories.Create(sql, me, budget, "Casa", 1, ("Luz", SubCategoryType.Regular));
        await TestMoney.PoolEntry(sql, me, budget, "2027-01-10", 5000m);
        await TestMoney.MonthBudget(sql, me, budget, 2027, 2, 1200m);
        await TestMoney.MonthBudget(sql, me, budget, 2027, 3, 100m, closed: true);
        await TestMoney.Allocation(sql, me, budget, subs[0], 2027, 2, 1150m);

        var below = await Set(me, budget, 2027, 2, 1100m, await TestMoney.MonthVersion(sql, budget, 2));
        var closed = await Set(me, budget, 2027, 3, 200m, await TestMoney.MonthVersion(sql, budget, 3));

        Assert.Equal("Month budget can't be less than what is already assigned ($1,150.00)", Assert.Single(below.Errors).Message);
        Assert.Equal("2027-03 is closed", Assert.Single(closed.Errors).Message);
    }

    [Fact]
    public async Task Only_editors_set_month_budgets()
    {
        var (_, budget) = await OwnBudget(sql);
        var viewer = await TestUsers.Create(sql);
        await TestBudgets.AddMember(sql, budget, viewer, BudgetRole.Viewer);

        Assert.IsType<ForbiddenError>(Assert.Single((await Set(viewer, budget, 2027, 2, 10m)).Errors));
        Assert.IsType<NotFoundError>(Assert.Single((await Set(await TestUsers.Create(sql), budget, 2027, 2, 10m)).Errors));
    }

    private Task<Result<MonthPlan>> Set(int userId, int budgetId, int year, int month, decimal? amount, string? ifMatch = null) =>
        Run(sql, userId, (db, access, balances) => new SetMonthBudgetService(db, access, balances)
            .Handle(new SetMonthBudgetInput(budgetId, year, month, amount, ifMatch), CancellationToken.None));
}
