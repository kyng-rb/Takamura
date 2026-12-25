using FluentResults;
using Takamura.Application.Common;
using Takamura.Application.Features.SinkingFunds;
using Takamura.Application.Features.SinkingFunds.CloseCycle;
using Takamura.Application.Features.SinkingFunds.RetrieveProgress;
using Takamura.Application.Features.SinkingFunds.SetTarget;
using static Takamura.Application.Tests.TestServices;

namespace Takamura.Application.Tests.Features.SinkingFunds;

// UC-035, UC-036: GET api/budgets/{id}/sinking-funds?year&month. Today is 2027-03-01.
[Collection(SqlServerTests.Name)]
public sealed class RetrieveProgressServiceTests(SqlServerFixture sql)
{
    [Fact]
    public async Task Lists_every_sinking_fund_in_tree_order_with_this_months_figures_and_totals()
    {
        var funds = await FundScenario.Arrange(sql);
        await funds.Target(sql, new(funds.Seguro, 1200m, 2027, 12, "Yearly", 2027, 1, null));
        foreach (var month in new[] { 1, 2, 3 })
        {
            await TestMoney.Month(sql, funds.Me, funds.Budget, 2027, month, (funds.Seguro, 100m));
        }

        var report = (await Retrieve(funds.Me, new(funds.Budget, null, null))).Value;

        Assert.Equal(("USD", 2027, 3), (report.Currency, report.Year, report.Month));
        Assert.Equal([funds.Seguro, funds.Navidad], report.Funds.Select(f => f.SubCategoryId));
        var seguro = report.Funds[0];
        Assert.Equal(
            ("Seguro del carro", (decimal?)1200m, (int?)2027, (int?)12, (Recurrence?)Recurrence.Yearly, 300m, 200m, 100m),
            (seguro.SubCategory, seguro.TargetAmount, seguro.DueYear, seguro.DueMonth, seguro.Recurrence, seguro.Available, seguro.CarriedIn, seguro.AssignedThisMonth));
        Assert.Equal(
            ((int?)10, (decimal?)1000m, (decimal?)25.0m, (decimal?)100m, (decimal?)100m, FundStatus.OnTrack),
            (seguro.MonthsLeft, seguro.Remaining, seguro.Percent, seguro.SuggestedContribution, seguro.EvenSplit, seguro.Status));
        Assert.NotNull(seguro.RowVersion);
        var navidad = report.Funds[1];
        Assert.Equal(
            (FundStatus.NoTarget, (decimal?)null, (int?)null, (decimal?)null, (decimal?)null, (decimal?)null, (string?)null, 0m),
            (navidad.Status, navidad.TargetAmount, navidad.MonthsLeft, navidad.Remaining, navidad.SuggestedContribution, navidad.Percent, navidad.RowVersion, navidad.Available));
        Assert.Equal(new FundTotals(1200m, 300m, 100m), report.Totals);
    }

    [Fact]
    public async Task A_past_month_shows_the_cycle_that_applied_to_it()
    {
        var funds = await FundScenario.Arrange(sql);
        var target = await funds.Target(sql, new(funds.Seguro, 300m, 2027, 2, "Yearly", 2027, 1, null));
        await TestMoney.Month(sql, funds.Me, funds.Budget, 2027, 1, (funds.Seguro, 150m));
        await TestMoney.Month(sql, funds.Me, funds.Budget, 2027, 2, (funds.Seguro, 150m));
        await TestMoney.Bill(sql, funds.Me, funds.Budget, "2027-02-15", (funds.Seguro, 300m));
        await Run(sql, funds.Me, (db, access, balances) =>
            new CloseCycleService(db, access, balances, Today).Handle(new CloseCycleInput(funds.Seguro, 2027, 2, target.RowVersion), CancellationToken.None));

        var february = await Seguro(funds, 2027, 2);
        var january = await Seguro(funds, 2027, 1);
        var march = await Seguro(funds, null, null);
        var december = await Seguro(funds, 2026, 12);

        Assert.Equal(((int?)2027, (int?)2, 0m, FundStatus.OnTrack, (decimal?)150m), (february.DueYear, february.DueMonth, february.Available, february.Status, february.SuggestedContribution));
        Assert.Equal(((int?)2, FundStatus.OnTrack), (january.DueMonth, january.Status));
        Assert.Equal(((int?)2028, (int?)2, FundStatus.Behind, (decimal?)25m), (march.DueYear, march.DueMonth, march.Status, march.SuggestedContribution));
        Assert.Equal(((int?)2027, (int?)2), (february.ClosedYear, february.ClosedMonth));
        Assert.Equal(((int?)null, (int?)null), (march.ClosedYear, march.ClosedMonth));
        Assert.Equal(((int?)2028, FundStatus.NotStarted, (decimal?)0m), (december.DueYear, december.Status, december.SuggestedContribution));
    }

    [Fact]
    public async Task Lists_an_archived_fund_only_while_it_holds_money_or_has_a_cycle()
    {
        var funds = await FundScenario.Arrange(sql);
        await funds.Target(sql, new(funds.Navidad, 400m, 2027, 12, "None", 2027, 1, null));
        await TestMoney.Month(sql, funds.Me, funds.Budget, 2027, 1, (funds.Navidad, 450m), (funds.Viejo, 50m));
        await TestCategories.ArchiveSubCategory(sql, funds.Navidad);

        var report = (await Retrieve(funds.Me, new(funds.Budget, 2027, 3))).Value;

        Assert.Equal([funds.Seguro, funds.Navidad, funds.Viejo], report.Funds.Select(f => f.SubCategoryId));
        Assert.Equal((FundStatus.Funded, (decimal?)112.5m, (decimal?)null), (report.Funds[1].Status, report.Funds[1].Percent, report.Funds[1].EvenSplit));
        Assert.Equal((FundStatus.NoTarget, 50m), (report.Funds[2].Status, report.Funds[2].Available));
        Assert.Equal(new FundTotals(400m, 500m, 0m), report.Totals);
    }

    [Theory]
    [InlineData(2027, null, "Year and month go together")]
    [InlineData(2027, 13, "Month must be between 1 and 12")]
    [InlineData(1999, 1, "Year must be between 2000 and 2100")]
    public async Task Rejects_a_month_that_does_not_exist(int? year, int? month, string error)
    {
        var funds = await FundScenario.Arrange(sql);

        Assert.Equal(error, Assert.Single((await Retrieve(funds.Me, new(funds.Budget, year, month))).Errors).Message);
    }

    [Fact]
    public async Task A_stranger_sees_nothing()
    {
        var funds = await FundScenario.Arrange(sql);

        Assert.IsType<NotFoundError>(Assert.Single((await Retrieve(await TestUsers.Create(sql), new(funds.Budget, null, null))).Errors));
    }

    private async Task<SinkingFundMonth> Seguro(FundScenario funds, int? year, int? month) =>
        (await Retrieve(funds.Me, new(funds.Budget, year, month))).Value.Funds.Single(f => f.SubCategoryId == funds.Seguro);

    private Task<Result<SinkingFundsReport>> Retrieve(int userId, RetrieveProgressInput input) =>
        Run(sql, userId, (db, access, balances) => new RetrieveProgressService(db, access, balances, Today).Handle(input, CancellationToken.None));
}
