using FluentResults;
using Takamura.Application.Common;
using Takamura.Application.Features.Categories;
using Takamura.Application.Features.Months;
using Takamura.Application.Features.Months.Close;
using Takamura.Application.Features.Months.Delete;
using Takamura.Application.Features.Months.Reopen;
using Takamura.Application.Features.Months.Retrieve;
using static Takamura.Application.Tests.TestServices;

namespace Takamura.Application.Tests.Features.Months;

// UC-022 (GET api/budgets/{id}/months), UC-042 A2 (DELETE api/months/{id}), UC-043 (close and reopen).
[Collection(SqlServerTests.Name)]
public sealed class MonthLifecycleServiceTests(SqlServerFixture sql)
{
    [Fact]
    public async Task Shows_the_pool_and_the_month_as_the_catalog_defines_them()
    {
        var (me, budget, subs) = await Planned();
        await TestMoney.PoolEntry(sql, me, budget, "2027-02-03", 300m);
        await TestMoney.PoolEntry(sql, me, budget, "2027-02-04", -100m);

        var february = (await Retrieve(me, budget, 2027, 2)).Value;

        Assert.Equal(new MonthPool(1000m, 300m, 100m, 800m, 400m), february.Pool);
        Assert.Equal((800m, 500m, 300m, MonthStatus.Open, 400m), (february.Month.MonthBudget, february.Month.Allocated, february.Month.LeftToAssign, february.Month.State, february.Month.CanRaiseBy));
        Assert.NotNull(february.Month.RowVersion);
    }

    [Fact]
    public async Task A_month_without_a_budget_is_not_set_and_defaults_to_this_month()
    {
        var (me, budget, _) = await Planned();

        var march = (await Retrieve(me, budget, null, null)).Value;

        Assert.Equal((2027, 3, MonthStatus.NotSet, 0m, 200m), (march.Month.Year, march.Month.Month, march.Month.State, march.Month.MonthBudget, march.Pool.Balance));
        Assert.Null(march.Month.MonthBudgetId);
        Assert.Null(march.Month.RowVersion);
    }

    [Theory]
    [InlineData(2027, null, "Year and month go together")]
    [InlineData(null, 2, "Year and month go together")]
    [InlineData(2027, 0, "Month must be between 1 and 12")]
    public async Task Rejects_a_partial_or_invalid_month(int? year, int? month, string error)
    {
        var (me, budget, _) = await Planned();

        Assert.Equal(error, Assert.Single((await Retrieve(me, budget, year, month)).Errors).Message);
    }

    [Fact]
    public async Task Closes_only_when_everything_is_assigned_and_reopens()
    {
        var (me, budget, subs) = await Planned();
        var february = await MonthId(me, budget);

        var early = await Close(me, february, await TestMoney.MonthVersion(sql, budget, 2));
        await TestMoney.Allocation(sql, me, budget, subs[1], 2027, 2, 300m);
        var closed = (await Close(me, february, await TestMoney.MonthVersion(sql, budget, 2))).Value;
        var again = (await Close(me, february, closed.RowVersion)).Value;
        var reopened = (await Reopen(me, february, again.RowVersion)).Value;

        Assert.Equal("2027-02 can't be closed: $300.00 of its budget is still unassigned", Assert.Single(early.Errors).Message);
        Assert.Equal((MonthStatus.Closed, 0m), (closed.State, closed.LeftToAssign));
        Assert.NotNull(closed.ClosedAt);
        Assert.Equal((closed.ClosedAt, closed.RowVersion), (again.ClosedAt, again.RowVersion));
        Assert.Equal(MonthStatus.Open, reopened.State);
        Assert.Null(reopened.ClosedAt);
    }

    [Fact]
    public async Task Deletes_a_month_budget_only_without_allocations_and_open()
    {
        var (me, budget, _) = await Planned();
        var withAllocations = await MonthId(me, budget);
        var closed = await TestMoney.MonthBudget(sql, me, budget, 2027, 4, 100m, closed: true);
        var empty = await TestMoney.MonthBudget(sql, me, budget, 2027, 5, 100m);

        var refused = await Delete(me, withAllocations, await TestMoney.MonthVersion(sql, budget, 2));
        var closedRefused = await Delete(me, closed, await TestMoney.MonthVersion(sql, budget, 4));
        var deleted = await Delete(me, empty, await TestMoney.MonthVersion(sql, budget, 5));

        Assert.Equal("Remove the month's allocations before deleting its budget", Assert.Single(refused.Errors).Message);
        Assert.Equal("2027-04 is closed", Assert.Single(closedRefused.Errors).Message);
        Assert.True(deleted.IsSuccess);
        Assert.Equal(MonthStatus.NotSet, (await Retrieve(me, budget, 2027, 5)).Value.Month.State);
    }

    [Fact]
    public async Task Month_actions_need_the_version_and_a_month_budget_the_caller_sees()
    {
        var (me, budget, _) = await Planned();
        var february = await MonthId(me, budget);

        Assert.IsType<PreconditionRequiredError>(Assert.Single((await Close(me, february, null)).Errors));
        Assert.IsType<PreconditionFailedError>(Assert.Single((await Reopen(me, february, "1")).Errors));
        Assert.Equal("Month budget does not exist", Assert.IsType<NotFoundError>(Assert.Single((await Delete(await TestUsers.Create(sql), february, "1")).Errors)).Message);
    }

    // January: 1,000 in the pool. February takes 800 and assigns 500 to Luz.
    private async Task<(int Me, int Budget, int[] SubCategories)> Planned()
    {
        var (me, budget) = await OwnBudget(sql);
        var (_, subs) = await TestCategories.Create(sql, me, budget, "Casa", 1, ("Luz", SubCategoryType.Regular), ("Agua", SubCategoryType.Regular));
        await TestMoney.PoolEntry(sql, me, budget, "2027-01-10", 1000m);
        await TestMoney.MonthBudget(sql, me, budget, 2027, 2, 800m);
        await TestMoney.Allocation(sql, me, budget, subs[0], 2027, 2, 500m);
        return (me, budget, subs);
    }

    private async Task<int> MonthId(int me, int budget) => (await Retrieve(me, budget, 2027, 2)).Value.Month.MonthBudgetId!.Value;

    private Task<Result<MonthOverview>> Retrieve(int userId, int budgetId, int? year, int? month) =>
        Run(sql, userId, (db, access, balances) => new RetrieveMonthService(db, access, balances, Today)
            .Handle(new RetrieveMonthInput(budgetId, year, month), CancellationToken.None));

    private Task<Result<MonthPlan>> Close(int userId, int monthBudgetId, string? ifMatch) =>
        Run(sql, userId, (db, access, balances) => new CloseMonthService(db, access, balances, TimeProvider.System)
            .Handle(new CloseMonthInput(monthBudgetId, ifMatch), CancellationToken.None));

    private Task<Result<MonthPlan>> Reopen(int userId, int monthBudgetId, string? ifMatch) =>
        Run(sql, userId, (db, access, balances) => new ReopenMonthService(db, access, balances)
            .Handle(new ReopenMonthInput(monthBudgetId, ifMatch), CancellationToken.None));

    private Task<Result> Delete(int userId, int monthBudgetId, string? ifMatch) =>
        Run(sql, userId, (db, access, _) => new DeleteMonthBudgetService(db, access)
            .Handle(new DeleteMonthBudgetInput(monthBudgetId, ifMatch), CancellationToken.None));
}
