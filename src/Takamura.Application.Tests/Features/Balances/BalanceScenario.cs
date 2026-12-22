using Takamura.Application.Features.Bills;
using Takamura.Application.Features.Categories;
using static Takamura.Application.Tests.TestServices;

namespace Takamura.Application.Tests.Features.Balances;

/// <summary>
/// One budget across the turn of the year, shared by the year-to-date (UC-032) and cash balance (UC-044) tests.
/// 2026-12: +1,000 in; budget 100; Comida 100, spent 30. 2027-01: budget 310; Luz 50, Comida 100, Navidad 150, Gas 10; Luz spent 80.
/// 2027-02: −100 out; budget 80; Navidad 50; Comida spent 20; a bill in córdobas with no rate. Gas and Viejo are archived.
/// Money in − out − spent = 1,000 − 100 − 130 = 770.
/// </summary>
internal sealed record BalanceScenario(int Me, int Budget, int Luz, int Comida, int Gas, int Navidad)
{
    /// <summary>Casa (Luz, Comida, Gas, Viejo) and Ahorro (Navidad, a sinking fund) in a budget of its own.</summary>
    public static async Task<(int Me, int Budget, int[] Casa, int Navidad)> Tree(SqlServerFixture sql)
    {
        var (me, budget) = await OwnBudget(sql);
        var (_, casa) = await TestCategories.Create(sql, me, budget, "Casa", 1, ("Luz", SubCategoryType.Regular), ("Comida", SubCategoryType.Regular), ("Gas", SubCategoryType.Regular), ("Viejo", SubCategoryType.Regular));
        var (_, ahorro) = await TestCategories.Create(sql, me, budget, "Ahorro", 2, ("Navidad", SubCategoryType.SinkingFund));
        return (me, budget, casa, ahorro[0]);
    }

    public static async Task<BalanceScenario> Arrange(SqlServerFixture sql)
    {
        var (me, budget, casa, navidad) = await Tree(sql);
        var data = new BalanceScenario(me, budget, casa[0], casa[1], casa[2], navidad);
        await TestMoney.PoolEntry(sql, me, budget, "2026-12-01", 1000m);
        await TestMoney.PoolEntry(sql, me, budget, "2027-02-01", -100m, "Retiro");
        await TestMoney.MonthBudget(sql, me, budget, 2026, 12, 100m);
        await TestMoney.MonthBudget(sql, me, budget, 2027, 1, 310m);
        await TestMoney.MonthBudget(sql, me, budget, 2027, 2, 80m);
        foreach (var (subCategory, year, month, amount) in new[]
        {
            (data.Comida, 2026, 12, 100m), (data.Luz, 2027, 1, 50m), (data.Comida, 2027, 1, 100m), (data.Navidad, 2027, 1, 150m), (data.Gas, 2027, 1, 10m), (data.Navidad, 2027, 2, 50m),
        })
        {
            await TestMoney.Allocation(sql, me, budget, subCategory, year, month, amount);
        }

        await TestMoney.Bill(sql, me, budget, "2026-12-15", (data.Comida, 30m));
        await TestMoney.Bill(sql, me, budget, "2027-01-10", (data.Luz, 80m));
        await TestMoney.Bill(sql, me, budget, "2027-02-05", (data.Comida, 20m));
        await TestMoney.Bill(sql, me, budget, "2027-02-20", "Pali", Currency.NIO, (data.Comida, 365m));
        await TestCategories.ArchiveSubCategory(sql, data.Gas);
        await TestCategories.ArchiveSubCategory(sql, casa[3]);
        return data;
    }
}
