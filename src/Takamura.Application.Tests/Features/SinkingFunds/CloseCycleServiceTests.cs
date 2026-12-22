using FluentResults;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Features.SinkingFunds;
using Takamura.Application.Features.SinkingFunds.CloseCycle;
using Takamura.Application.Features.SinkingFunds.SetTarget;
using static Takamura.Application.Tests.TestServices;

namespace Takamura.Application.Tests.Features.SinkingFunds;

// UC-037: POST api/sinking-funds/{subCategoryId}/close-cycle { paidYear, paidMonth } with If-Match. Today is 2027-03-01.
[Collection(SqlServerTests.Name)]
public sealed class CloseCycleServiceTests(SqlServerFixture sql)
{
    [Fact]
    public async Task Closing_a_yearly_cycle_starts_the_next_one_the_month_after_due_twelve_months_later()
    {
        var funds = await FundScenario.Arrange(sql);
        await TestMoney.Month(sql, funds.Me, funds.Budget, 2027, 3, (funds.Seguro, 1200m));
        await TestMoney.Bill(sql, funds.Me, funds.Budget, "2027-03-01", (funds.Seguro, 1150m));
        var target = await funds.Target(sql, new(funds.Seguro, 1200m, 2027, 3, "Yearly", 2026, 4, null));

        var cycles = (await Close(funds.Me, new(funds.Seguro, 2027, 3, target.RowVersion))).Value;

        Assert.Equal((2026, 4, 2027, 3), (cycles.Closed.StartYear, cycles.Closed.StartMonth, cycles.Closed.DueYear, cycles.Closed.DueMonth));
        var next = Assert.IsType<FundTarget>(cycles.Next);
        Assert.Equal(
            (1200m, 2027, 4, 2028, 3, Recurrence.Yearly, FundStatus.NotStarted, 0m, 1200m),
            (next.TargetAmount, next.StartYear, next.StartMonth, next.DueYear, next.DueMonth, next.Recurrence, next.Status, next.SuggestedContribution, next.Remaining));
        Assert.Equal(next, (await FundScenario.RetrieveTarget(sql, funds.Me, funds.Seguro)).Value);
        Assert.Equal([(CycleState.Closed, (int?)2027, (int?)3), (CycleState.Active, null, null)], await Cycles(funds.Seguro));
    }

    [Fact]
    public async Task A_one_off_cycle_closes_with_nothing_after_it_even_on_an_archived_fund()
    {
        var funds = await FundScenario.Arrange(sql);
        var target = await funds.Target(sql, new(funds.Navidad, 800m, 2027, 2, "None", 2027, 1, null));
        await TestCategories.ArchiveSubCategory(sql, funds.Navidad);

        var cycles = (await Close(funds.Me, new(funds.Navidad, 2027, 2, target.RowVersion))).Value;

        Assert.Null(cycles.Next);
        Assert.IsType<NotFoundError>(Assert.Single((await FundScenario.RetrieveTarget(sql, funds.Me, funds.Navidad)).Errors));
        Assert.Equal("Sinking-fund target does not exist", Assert.Single((await Close(funds.Me, new(funds.Navidad, 2027, 2, target.RowVersion))).Errors).Message);
    }

    [Theory]
    [InlineData(null, null, "Paid month must be between 1 and 12|Paid year must be between 2000 and 2100")]
    [InlineData(2027, 4, "Paid month must not be in the future")]
    [InlineData(2027, 1, "Paid month must be within 3 months of the due month")]
    [InlineData(2026, 12, "Paid month must not be before the start month|Paid month must be within 3 months of the due month")]
    public async Task Refuses_a_paid_month_that_cannot_close_this_cycle(int? year, int? month, string errors)
    {
        var funds = await FundScenario.Arrange(sql);
        var target = await funds.Target(sql, new(funds.Seguro, 1200m, 2027, 12, "Yearly", 2027, 1, null));

        var closed = await Close(funds.Me, new(funds.Seguro, year, month, target.RowVersion));

        Assert.Equal(errors.Split('|'), closed.Errors.Select(e => e.Message));
        Assert.Equal([(CycleState.Active, null, null)], await Cycles(funds.Seguro));
    }

    [Fact]
    public async Task Closing_names_the_version_read()
    {
        var funds = await FundScenario.Arrange(sql);
        await funds.Target(sql, new(funds.Seguro, 1200m, 2027, 3, "Yearly", 2027, 1, null));

        Assert.IsType<PreconditionRequiredError>(Assert.Single((await Close(funds.Me, new(funds.Seguro, 2027, 3, null))).Errors));
        Assert.IsType<PreconditionFailedError>(Assert.Single((await Close(funds.Me, new(funds.Seguro, 2027, 3, "1"))).Errors));
        Assert.Equal("SubCategory does not exist", Assert.IsType<NotFoundError>(Assert.Single((await Close(await TestUsers.Create(sql), new(funds.Seguro, 2027, 3, "1"))).Errors)).Message);
    }

    private Task<Result<ClosedCycle>> Close(int userId, CloseCycleInput input) =>
        Run(sql, userId, (db, access, balances) => new CloseCycleService(db, access, balances, Today).Handle(input, CancellationToken.None));

    private async Task<List<(CycleState, int?, int?)>> Cycles(int subCategoryId)
    {
        await using var db = sql.CreateContext(new());
        var cycles = await db.SinkingFundTargets.IgnoreQueryFilters().Where(t => t.SubCategoryId == subCategoryId).OrderBy(t => t.Id)
            .Select(t => new { t.State, t.ClosedYear, t.ClosedMonth }).ToListAsync();
        return [.. cycles.Select(c => (c.State, c.ClosedYear, c.ClosedMonth))];
    }
}
