using FluentResults;
using Takamura.Application.Common;
using Takamura.Application.Features.Balances.Retrieve;
using Takamura.Application.Features.Categories;
using static Takamura.Application.Tests.TestServices;

namespace Takamura.Application.Tests.Features.Balances;

// UC-031: GET api/budgets/{id}/balances?year&month&overspentOnly, catalog §4.2 per envelope and month.
[Collection(SqlServerTests.Name)]
public sealed class RetrieveBalancesServiceTests(SqlServerFixture sql)
{
    [Fact]
    public async Task Rolls_every_envelope_over_in_tree_order_with_subtotals_and_totals()
    {
        var data = await Data();

        var february = Assert.Single((await Retrieve(data, 2027, 2)).Value.Months);

        Assert.Equal((2027, 2), (february.Year, february.Month));
        Assert.Equal(["Casa", "Ahorro"], february.Categories.Select(c => c.Category));
        var casa = february.Categories[0];
        Assert.Equal(["Luz", "Comida", "Viejo"], casa.SubCategories.Select(s => s.SubCategory));
        Assert.Equal(new EnvelopeBalance(data.Luz, "Luz", SubCategoryType.Regular, false, -30m, 0m, 5m, -35m, true, "2027-01"), casa.SubCategories[0]);
        Assert.Equal((80m, 10m, 0m, 90m, false, (string?)null), (casa.SubCategories[1].CarriedIn, casa.SubCategories[1].Assigned, casa.SubCategories[1].Spent, casa.SubCategories[1].Available, casa.SubCategories[1].Overspent, casa.SubCategories[1].OverspentSince));
        Assert.True(casa.SubCategories[2].Archived);
        Assert.Equal(new BalanceTotals(10m, 5m, 65m), casa.Subtotal);
        Assert.Equal([new TypeTotals(SubCategoryType.Regular, 10m, 5m, 65m), new TypeTotals(SubCategoryType.SinkingFund, 100m, 0m, 300m)], february.ByType);
        Assert.Equal(new BalanceTotals(110m, 5m, 365m), february.Totals);
    }

    [Fact]
    public async Task A_year_returns_every_month_and_before_the_first_month_everything_is_zero()
    {
        var data = await Data();

        var months = (await Retrieve(data, 2026, null)).Value.Months;
        var year = (await Retrieve(data, 2027, null)).Value.Months;

        Assert.Equal(12, months.Count);
        Assert.All(months.SelectMany(m => m.Categories).SelectMany(c => c.SubCategories), s => Assert.Equal(0m, s.Available));
        Assert.Equal(Enumerable.Range(1, 12), year.Select(m => m.Month));
        Assert.Equal(-35m, year[11].Categories[0].SubCategories[0].Available);
    }

    [Fact]
    public async Task Overspent_only_keeps_the_overspent_rows_and_the_default_is_this_month()
    {
        var data = await Data();

        var overspent = Assert.Single((await Retrieve(data, null, null, overspentOnly: true)).Value.Months);

        Assert.Equal((2027, 3), (overspent.Year, overspent.Month));
        var casa = Assert.Single(overspent.Categories);
        Assert.Equal(["Luz"], casa.SubCategories.Select(s => s.SubCategory));
    }

    [Theory]
    [InlineData(null, 2, "Year is required")]
    [InlineData(1999, null, "Year must be between 2000 and 2100")]
    [InlineData(2027, 13, "Month must be between 1 and 12")]
    public async Task Rejects_an_invalid_period(int? year, int? month, string error)
    {
        var data = await Data();

        Assert.Equal(error, Assert.Single((await Retrieve(data, year, month)).Errors).Message);
    }

    [Fact]
    public async Task A_stranger_sees_no_balances()
    {
        var data = await Data();

        Assert.IsType<NotFoundError>(Assert.Single((await Retrieve(data with { Me = await TestUsers.Create(sql) }, 2027, 2)).Errors));
    }

    private sealed record Arranged(int Me, int Budget, int Luz);

    // January: Luz 50 assigned, 80 spent (−30); Comida 100, 20 spent; Navidad 200; Viejo (archived) 10; Gas (archived) nothing.
    // February: Luz 5 spent; Comida 10 assigned; Navidad 100 assigned.
    private async Task<Arranged> Data()
    {
        var (me, budget) = await OwnBudget(sql);
        var (_, casa) = await TestCategories.Create(sql, me, budget, "Casa", 1, ("Luz", SubCategoryType.Regular), ("Comida", SubCategoryType.Regular), ("Gas", SubCategoryType.Regular), ("Viejo", SubCategoryType.Regular));
        var (_, ahorro) = await TestCategories.Create(sql, me, budget, "Ahorro", 2, ("Navidad", SubCategoryType.SinkingFund));
        var (luz, comida, gas, viejo, navidad) = (casa[0], casa[1], casa[2], casa[3], ahorro[0]);
        await TestMoney.PoolEntry(sql, me, budget, "2027-01-02", 1000m);
        await TestMoney.MonthBudget(sql, me, budget, 2027, 1, 360m);
        await TestMoney.MonthBudget(sql, me, budget, 2027, 2, 110m);
        foreach (var (subCategory, month, amount) in new[] { (luz, 1, 50m), (comida, 1, 100m), (navidad, 1, 200m), (viejo, 1, 10m), (comida, 2, 10m), (navidad, 2, 100m) })
        {
            await TestMoney.Allocation(sql, me, budget, subCategory, 2027, month, amount);
        }

        await TestMoney.Bill(sql, me, budget, "2027-01-15", (luz, 80m), (comida, 20m));
        await TestMoney.Bill(sql, me, budget, "2027-02-15", (luz, 5m));
        await TestCategories.ArchiveSubCategory(sql, gas);
        await TestCategories.ArchiveSubCategory(sql, viejo);
        return new Arranged(me, budget, luz);
    }

    private Task<Result<BalanceReport>> Retrieve(Arranged data, int? year, int? month, bool overspentOnly = false) =>
        Run(sql, data.Me, (db, access, balances) => new RetrieveBalancesService(db, access, balances, Today)
            .Handle(new RetrieveBalancesInput(data.Budget, year, month, overspentOnly), CancellationToken.None));
}
