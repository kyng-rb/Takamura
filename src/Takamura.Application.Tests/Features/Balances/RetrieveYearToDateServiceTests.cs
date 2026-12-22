using FluentResults;
using Takamura.Application.Features.Balances.YearToDate;
using Takamura.Application.Features.Categories;
using static Takamura.Application.Tests.TestServices;

namespace Takamura.Application.Tests.Features.Balances;

// UC-032: GET api/budgets/{id}/year-to-date?year&throughMonth.
[Collection(SqlServerTests.Name)]
public sealed class RetrieveYearToDateServiceTests(SqlServerFixture sql)
{
    [Fact]
    public async Task Sums_each_envelope_from_january_through_the_month_with_what_came_from_last_year()
    {
        var data = await BalanceScenario.Arrange(sql);

        var report = (await Retrieve(data, 2027, 2)).Value;

        Assert.Equal(("USD", 2027, 2), (report.Currency, report.Year, report.ThroughMonth));
        Assert.Equal(["Casa", "Ahorro"], report.Categories.Select(c => c.Category));
        Assert.Equal(
            [("Luz", false, 0m, 50m, 80m, -30m), ("Comida", false, 70m, 100m, 20m, 150m), ("Gas", true, 0m, 10m, 0m, 10m)],
            report.Categories[0].SubCategories.Select(s => (s.SubCategory, s.Archived, s.CarriedIntoYear, s.AssignedYtd, s.SpentYtd, s.AvailableAtEnd)));
        Assert.Equal(new YearToDateTotals(70m, 160m, 100m, 130m), report.Categories[0].Subtotal);
        Assert.Equal([new TypeYearToDate(SubCategoryType.Regular, 70m, 160m, 100m, 130m), new TypeYearToDate(SubCategoryType.SinkingFund, 0m, 200m, 0m, 200m)], report.ByType);
        Assert.Equal(new YearToDateTotals(70m, 360m, 100m, 330m), report.Totals);
        Assert.Equal((0m, 100m, 390m, 410m), (report.PoolInYtd, report.PoolOutYtd, report.MonthBudgetYtd, report.PoolAtEnd));
    }

    [Fact]
    public async Task Defaults_to_this_year_through_this_month_and_a_past_year_to_all_of_it()
    {
        var data = await BalanceScenario.Arrange(sql);

        var current = (await Retrieve(data, null, null)).Value;
        var past = (await Retrieve(data, 2026, null)).Value;

        Assert.Equal((2027, 3), (current.Year, current.ThroughMonth));
        Assert.Equal((2026, 12, 1000m, 100m), (past.Year, past.ThroughMonth, past.PoolInYtd, past.MonthBudgetYtd));
        Assert.Equal(new YearToDateTotals(0m, 100m, 30m, 70m), past.Totals);
    }

    [Theory]
    [InlineData(2028, null, "Year must not be in the future")]
    [InlineData(1999, null, "Year must be between 2000 and 2100")]
    [InlineData(2026, 13, "Through month must be between 1 and 12")]
    [InlineData(2027, 4, "Through month must not be in the future")]
    [InlineData(null, 4, "Through month must not be in the future")]
    public async Task Rejects_a_period_out_of_range_or_in_the_future(int? year, int? throughMonth, string error)
    {
        var data = await BalanceScenario.Arrange(sql);

        Assert.Equal(error, Assert.Single((await Retrieve(data, year, throughMonth)).Errors).Message);
    }

    private Task<Result<YearToDateReport>> Retrieve(BalanceScenario data, int? year, int? throughMonth) =>
        Run(sql, data.Me, (db, access, balances) => new RetrieveYearToDateService(db, access, balances, Today)
            .Handle(new RetrieveYearToDateInput(data.Budget, year, throughMonth), CancellationToken.None));
}
