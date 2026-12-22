using FluentResults;
using Takamura.Application.Common;
using Takamura.Application.Features.Balances.Monthly;
using Takamura.Application.Features.Bills;
using Takamura.Application.Features.Categories;
using static Takamura.Application.Tests.TestServices;

namespace Takamura.Application.Tests.Features.Balances;

// UC-039: GET api/budgets/{id}/monthly-spending?fromYear&fromMonth&toYear&toMonth&groupBy.
[Collection(SqlServerTests.Name)]
public sealed class RetrieveMonthlySpendingServiceTests(SqlServerFixture sql)
{
    [Fact]
    public async Task Compares_assigned_and_spent_per_category_with_averages_and_month_totals()
    {
        var plan = await Arrange();

        var report = (await Spending(plan.Me, Range(plan))).Value;

        Assert.Equal(["2027-01", "2027-02"], report.Months);
        Assert.Equal(
            [("Hogar", (SubCategoryType?)null, (150m, 45m), (160m, 30m), 37.5m, 155m), ("Autos", null, (100m, 0m), (100m, 0m), 0m, 100m)],
            report.Rows.Select(r => (r.Group.Name, r.Type, (r.Cells[0].Assigned, r.Cells[0].Spent), (r.Cells[1].Assigned, r.Cells[1].Spent), r.AverageSpent, r.AverageAssigned)));
        Assert.Equal(plan.Hogar, report.Rows[0].Group.Id);
        Assert.Equal(
            [new SpendingTotals("2027-01", 250m, 45m, 250m, 250m, 0m, 0), new SpendingTotals("2027-02", 260m, 30m, 260m, 260m, 20m, 1)],
            report.Totals);
    }

    [Fact]
    public async Task Groups_by_subcategory_or_type_and_leaves_out_archived_envelopes_with_nothing_in_the_range()
    {
        var plan = await Arrange();

        var bySub = (await Spending(plan.Me, Range(plan) with { GroupBy = "subcategory" })).Value;
        var byType = (await Spending(plan.Me, Range(plan) with { GroupBy = "TYPE" })).Value;

        Assert.Equal([("Luz", SubCategoryType.Regular), ("Ahorro", SubCategoryType.Saving), ("Seguro", SubCategoryType.SinkingFund)], bySub.Rows.Select(r => (r.Group.Name, r.Type!.Value)));
        Assert.Equal(["Regular", "Saving", "SinkingFund"], byType.Rows.Select(r => r.Group.Id));
        Assert.Equal((50m, 45m), (byType.Rows[0].Cells[0].Assigned, byType.Rows[0].Cells[0].Spent));
    }

    [Fact]
    public async Task Defaults_to_the_last_12_months_and_rejects_a_bad_range()
    {
        var plan = await Arrange();

        var last = (await Spending(plan.Me, new(plan.Budget))).Value;

        Assert.Equal(("2026-04", "2027-03", 12), (last.Months[0], last.Months[^1], last.Months.Count));
        Assert.Equal("Range must be at most 24 months", Assert.Single((await Spending(plan.Me, new(plan.Budget, 2025, 1, 2027, 1))).Errors).Message);
        Assert.Equal(
            ["From must be less than or equal to To", "Group by must be one of: category, subcategory, type"],
            (await Spending(plan.Me, new(plan.Budget, 2027, 2, 2027, 1, "envelope"))).Errors.Select(e => e.Message));
        Assert.Equal("Year and month go together", Assert.Single((await Spending(plan.Me, new(plan.Budget, 2027))).Errors).Message);
        Assert.IsType<NotFoundError>(Assert.Single((await Spending(await TestUsers.Create(sql), Range(plan))).Errors));
    }

    private sealed record Plan(int Me, int Budget, int Hogar);

    // Hogar: Luz, Viejo (archived, never used), Ahorro (saving). Autos: Seguro (fund). January and February are funded and spent;
    // February also has money out of the pool and a bill in córdobas with no rate.
    private async Task<Plan> Arrange()
    {
        var (me, budget) = await OwnBudget(sql);
        var (hogar, home) = await TestCategories.Create(sql, me, budget, "Hogar", 1, ("Luz", SubCategoryType.Regular), ("Viejo", SubCategoryType.Regular), ("Ahorro", SubCategoryType.Saving));
        var (_, cars) = await TestCategories.Create(sql, me, budget, "Autos", 2, ("Seguro", SubCategoryType.SinkingFund));
        await TestCategories.ArchiveSubCategory(sql, home[1]);
        await TestMoney.Month(sql, me, budget, 2027, 1, (home[0], 50), (home[2], 100), (cars[0], 100));
        await TestMoney.Month(sql, me, budget, 2027, 2, (home[0], 60), (home[2], 100), (cars[0], 100));
        await TestMoney.PoolEntry(sql, me, budget, "2027-02-10", -20, "Retiro");
        await TestMoney.Bill(sql, me, budget, "2027-01-15", (home[0], 45m));
        await TestMoney.Bill(sql, me, budget, "2027-02-15", (home[0], 30m));
        await TestMoney.Bill(sql, me, budget, "2027-02-20", "Taller", Currency.NIO, (cars[0], 150m));
        return new Plan(me, budget, hogar);
    }

    private static RetrieveMonthlySpendingInput Range(Plan plan) => new(plan.Budget, 2027, 1, 2027, 2);

    private Task<Result<MonthlySpending>> Spending(int userId, RetrieveMonthlySpendingInput input) =>
        Run(sql, userId, (db, access, balances) => new RetrieveMonthlySpendingService(db, access, balances, Today).Handle(input, CancellationToken.None));
}
