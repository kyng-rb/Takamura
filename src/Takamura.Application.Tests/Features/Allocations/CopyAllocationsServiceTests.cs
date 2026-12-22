using FluentResults;
using Takamura.Application.Common;
using Takamura.Application.Features.Allocations.Copy;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Features.Categories;
using Takamura.Application.Features.SinkingFunds;
using static Takamura.Application.Tests.TestServices;

namespace Takamura.Application.Tests.Features.Allocations;

// UC-023: POST api/budgets/{id}/copy-allocations { fromYear, fromMonth, toYear, toMonth, sinkingFunds }.
[Collection(SqlServerTests.Name)]
public sealed class CopyAllocationsServiceTests(SqlServerFixture sql)
{
    [Fact]
    public async Task Copies_a_month_into_a_new_one_with_funds_at_their_suggestion_and_a_second_run_creates_nothing()
    {
        var plan = await Arrange(1310m);

        var copied = (await Copy(plan.Me, Input(plan))).Value;
        var again = (await Copy(plan.Me, Input(plan))).Value;

        Assert.Equal([(plan.Hipoteca, 500m), (plan.Luz, 50m), (plan.Seguro, 110m), (plan.Navidad, 30m)], copied.Created.Select(c => (c.SubCategoryId, c.Amount)));
        Assert.Equal("Cuota", copied.Created[0].Description);
        Assert.Equal([new SkippedAllocation(plan.Viejo, SkipReason.Archived)], copied.Skipped);
        Assert.Equal((690m, 0m), (copied.MonthBudget, copied.LeftToAssign));
        Assert.Empty(again.Created);
        Assert.Equal([SkipReason.AlreadyAllocated, SkipReason.AlreadyAllocated, SkipReason.Archived, SkipReason.AlreadyAllocated, SkipReason.AlreadyAllocated], again.Skipped.Select(s => s.Reason));
    }

    [Fact]
    public async Task Copy_keeps_fund_amounts_and_a_covered_fund_is_skipped_when_suggested()
    {
        var covered = await Arrange(100m);
        var plan = await Arrange(1310m);

        var copied = (await Copy(plan.Me, Input(plan) with { SinkingFunds = "COPY" })).Value;
        var suggested = (await Copy(covered.Me, Input(covered))).Value;

        Assert.Contains((plan.Seguro, 100m), copied.Created.Select(c => (c.SubCategoryId, c.Amount)));
        Assert.Contains(new SkippedAllocation(covered.Seguro, SkipReason.FundCovered), suggested.Skipped);
    }

    [Fact]
    public async Task Fits_into_an_existing_month_budget_or_creates_nothing()
    {
        var plan = await Arrange(1310m);
        await TestMoney.MonthBudget(sql, plan.Me, plan.Budget, 2027, 2, 600m);
        await TestMoney.Allocation(sql, plan.Me, plan.Budget, plan.Luz, 2027, 2, 60m);
        var roomy = await Arrange(1310m);
        await TestMoney.MonthBudget(sql, roomy.Me, roomy.Budget, 2027, 2, 900m);

        var tight = await Copy(plan.Me, Input(plan));
        var fits = (await Copy(roomy.Me, Input(roomy))).Value;

        Assert.Equal("Assignments for 2027-02 would exceed the month budget by $100.00", Assert.Single(tight.Errors).Message);
        Assert.Equal((900m, 210m), (fits.MonthBudget, fits.LeftToAssign));
    }

    [Fact]
    public async Task Rejects_bad_months_a_closed_target_an_empty_source_and_a_pool_that_cannot_pay()
    {
        var plan = await Arrange(1310m, extraPool: false);
        var closed = await Arrange(1310m);
        await TestMoney.MonthBudget(sql, closed.Me, closed.Budget, 2027, 2, 900m, closed: true);
        var viewer = await TestBudgets.Member(sql, plan.Budget, BudgetRole.Viewer);

        Assert.Equal(
            ["From month must be between 1 and 12", "Sinking funds must be one of: Copy, Suggested"],
            (await Copy(plan.Me, Input(plan) with { FromMonth = 13, SinkingFunds = "half" })).Errors.Select(e => e.Message));
        Assert.Equal("Target month must be after the source month", Assert.Single((await Copy(plan.Me, Input(plan) with { ToMonth = 1 })).Errors).Message);
        Assert.Equal("There are no allocations in 2027-05 to copy", Assert.Single((await Copy(plan.Me, Input(plan) with { FromMonth = 5, ToMonth = 6 })).Errors).Message);
        Assert.Equal("2027-02 is closed", Assert.Single((await Copy(closed.Me, Input(closed))).Errors).Message);
        Assert.StartsWith("Pool for 2027-02 would be", Assert.Single((await Copy(plan.Me, Input(plan))).Errors).Message);
        Assert.IsType<ForbiddenError>(Assert.Single((await Copy(viewer, Input(plan))).Errors));
    }

    private sealed record Plan(int Me, int Budget, int Hipoteca, int Luz, int Viejo, int Seguro, int Navidad);

    // January: Hipoteca 500 ("Cuota"), Luz 50, Viejo 20 (archived since), Seguro 100 (a fund of target for the year), Navidad 30 (a fund with no target).
    private async Task<Plan> Arrange(decimal seguroTarget, bool extraPool = true)
    {
        var (me, budget) = await OwnBudget(sql);
        var (_, subs) = await TestCategories.Create(
            sql, me, budget, "Hogar", 1, ("Hipoteca", SubCategoryType.Regular), ("Luz", SubCategoryType.Regular), ("Viejo", SubCategoryType.Regular),
            ("Seguro", SubCategoryType.SinkingFund), ("Navidad", SubCategoryType.SinkingFund));
        await TestMoney.Month(sql, me, budget, 2027, 1, (subs[0], 500), (subs[1], 50), (subs[2], 20), (subs[3], 100), (subs[4], 30));
        await using (var db = sql.CreateContext(TestUsers.SignedIn(me)))
        {
            var hipoteca = db.Allocations.Single(a => a.SubCategoryId == subs[0]);
            hipoteca.Change(500, "Cuota");
            db.SinkingFundTargets.Add(SinkingFundTarget.Create(budget, subs[3], seguroTarget, new YearMonth(2027, 1), new YearMonth(2027, 12), Recurrence.None));
            await db.SaveChangesAsync();
        }

        await TestCategories.ArchiveSubCategory(sql, subs[2]);
        if (extraPool)
        {
            await TestMoney.PoolEntry(sql, me, budget, "2027-02-01", 1000);
        }

        return new Plan(me, budget, subs[0], subs[1], subs[2], subs[3], subs[4]);
    }

    private static CopyAllocationsInput Input(Plan plan) => new(plan.Budget, 2027, 1, 2027, 2, null);

    private Task<Result<CopiedAllocations>> Copy(int userId, CopyAllocationsInput input) =>
        Run(sql, userId, (db, access, balances) => new CopyAllocationsService(db, access, balances).Handle(input, CancellationToken.None));
}
