using FluentResults;
using Takamura.Application.Common;
using Takamura.Application.Features.Balances.CashBalance;
using Takamura.Application.Features.Categories;
using static Takamura.Application.Tests.TestServices;

namespace Takamura.Application.Tests.Features.Balances;

// UC-044: GET api/budgets/{id}/cash-balance?year&month.
[Collection(SqlServerTests.Name)]
public sealed class RetrieveCashBalanceServiceTests(SqlServerFixture sql)
{
    [Fact]
    public async Task Says_where_every_dollar_in_the_account_sits_at_the_end_of_a_month()
    {
        var data = await BalanceScenario.Arrange(sql);

        var cash = (await Retrieve(data, 2027, 2)).Value;

        Assert.Equal(("USD", 2027, 2), (cash.Currency, cash.Year, cash.Month));
        Assert.Equal((410m, 30m, 130m, 0m, 200m, 770m), (cash.Pool, cash.Unassigned, cash.Regular, cash.Saving, cash.SinkingFunds, cash.Total));
        Assert.Equal([new SavedEnvelope(data.Navidad, "Navidad", SubCategoryType.SinkingFund, 200m)], cash.BySubCategory);
        Assert.Equal(1, cash.MissingRateBills);
    }

    [Fact]
    public async Task The_total_is_money_in_minus_money_out_minus_every_bill()
    {
        var data = await BalanceScenario.Arrange(sql);

        var december = (await Retrieve(data, 2026, 12)).Value;
        var today = (await Retrieve(data, null, null)).Value;

        Assert.Equal((1000m - 30m, 0), (december.Total, december.MissingRateBills));
        Assert.Equal((2027, 3, 1000m - 100m - 130m), (today.Year, today.Month, today.Total));
    }

    [Theory]
    [InlineData(2027, null, "Year and month go together")]
    [InlineData(2027, 4, "Month must not be in the future")]
    [InlineData(2027, 13, "Month must be between 1 and 12")]
    [InlineData(1999, 1, "Year must be between 2000 and 2100")]
    public async Task Rejects_a_month_out_of_range_or_in_the_future(int? year, int? month, string error)
    {
        var data = await BalanceScenario.Arrange(sql);

        Assert.Equal(error, Assert.Single((await Retrieve(data, year, month)).Errors).Message);
    }

    [Fact]
    public async Task A_stranger_sees_nothing()
    {
        var data = await BalanceScenario.Arrange(sql);

        Assert.IsType<NotFoundError>(Assert.Single((await Retrieve(data with { Me = await TestUsers.Create(sql) }, 2027, 2)).Errors));
    }

    private Task<Result<CashBalance>> Retrieve(BalanceScenario data, int? year, int? month) =>
        Run(sql, data.Me, (db, access, balances) => new RetrieveCashBalanceService(db, access, balances, Today)
            .Handle(new RetrieveCashBalanceInput(data.Budget, year, month), CancellationToken.None));
}
