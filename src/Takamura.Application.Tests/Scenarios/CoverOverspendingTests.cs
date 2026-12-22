using Takamura.Application.Features.Allocations;
using Takamura.Application.Features.Allocations.Assign;
using Takamura.Application.Features.Balances.Retrieve;
using Takamura.Application.Features.Categories;
using static Takamura.Application.Tests.TestServices;

namespace Takamura.Application.Tests.Scenarios;

// UC-033: list the overspent envelopes (UC-031) and cover them by reassigning in the month being viewed (UC-019, DEC-020).
[Collection(SqlServerTests.Name)]
public sealed class CoverOverspendingTests(SqlServerFixture sql)
{
    [Fact]
    public async Task Moving_money_inside_a_closed_month_covers_an_overspent_envelope_and_clears_later_months()
    {
        var (me, budget) = await OwnBudget(sql);
        var (_, subs) = await TestCategories.Create(sql, me, budget, "Casa", 1, ("Luz", SubCategoryType.Regular), ("Comida", SubCategoryType.Regular));
        var (luz, comida) = (subs[0], subs[1]);
        await TestMoney.PoolEntry(sql, me, budget, "2027-01-02", 1000m);
        await TestMoney.MonthBudget(sql, me, budget, 2027, 2, 300m, closed: true);
        var luzAllocation = await TestMoney.Allocation(sql, me, budget, luz, 2027, 2, 100m);
        var comidaAllocation = await TestMoney.Allocation(sql, me, budget, comida, 2027, 2, 200m);
        await TestMoney.Bill(sql, me, budget, "2027-02-10", (luz, 130m));

        var before = await Overspent(me, budget, 3);
        var covered = await Run(sql, me, async (db, access, balances) => await new SetAllocationsService(db, access, balances).Handle(
            new SetAllocationsInput(budget, 2027, 2, [
                new(luz, 130m, null, await TestMoney.Version<Allocation>(sql, luzAllocation)),
                new(comida, 170m, null, await TestMoney.Version<Allocation>(sql, comidaAllocation))]),
            CancellationToken.None));
        var after = await Overspent(me, budget, 3);

        Assert.Equal([("Luz", -30m, "2027-02")], before);
        Assert.True(covered.IsSuccess);
        Assert.Equal(0m, covered.Value.LeftToAssign);
        Assert.Empty(covered.Value.Warnings);
        Assert.Empty(after);
    }

    private async Task<List<(string, decimal, string?)>> Overspent(int me, int budget, int month)
    {
        var report = (await Run(sql, me, (db, access, balances) => new RetrieveBalancesService(db, access, balances, Today)
            .Handle(new RetrieveBalancesInput(budget, 2027, month, OverspentOnly: true), CancellationToken.None))).Value;
        return [.. report.Months[0].Categories.SelectMany(c => c.SubCategories).Select(s => (s.SubCategory, s.Available, s.OverspentSince))];
    }
}
