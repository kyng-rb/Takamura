using FluentResults;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Features.SinkingFunds;
using Takamura.Application.Features.SinkingFunds.DeleteTarget;
using Takamura.Application.Features.SinkingFunds.SetTarget;
using static Takamura.Application.Tests.TestServices;

namespace Takamura.Application.Tests.Features.SinkingFunds;

// UC-034: PUT / GET / DELETE api/sinking-funds/{subCategoryId}, the active cycle. Today is 2027-03-01.
[Collection(SqlServerTests.Name)]
public sealed class FundTargetServiceTests(SqlServerFixture sql)
{
    [Fact]
    public async Task Creates_the_active_cycle_and_replaces_it_in_place_with_its_version()
    {
        var funds = await FundScenario.Arrange(sql);
        await TestMoney.Month(sql, funds.Me, funds.Budget, 2027, 3, (funds.Seguro, 120m));

        var created = (await Set(funds.Me, new(funds.Seguro, 1200m, 2027, 12, "yearly", null, null, null))).Value;

        Assert.True(created.Created);
        Assert.Equal(
            ("Seguro del carro", 1200m, 2027, 3, 2027, 12, Recurrence.Yearly, FundStatus.OnTrack, 120m, 1200m),
            (created.SubCategory, created.TargetAmount, created.StartYear, created.StartMonth, created.DueYear, created.DueMonth, created.Recurrence, created.Status, created.SuggestedContribution, created.Remaining));

        var replaced = (await Set(funds.Me, new(funds.Seguro, 1000m, 2027, 12, "None", 2027, 1, created.RowVersion))).Value;

        Assert.False(replaced.Created);
        Assert.Equal((1000m, 2027, 1, Recurrence.None, 100m), (replaced.TargetAmount, replaced.StartYear, replaced.StartMonth, replaced.Recurrence, replaced.SuggestedContribution));
        Assert.Equal(replaced, (await FundScenario.RetrieveTarget(sql, funds.Me, funds.Seguro)).Value);
        Assert.Equal(1, await Targets(funds.Seguro));
    }

    [Fact]
    public async Task Returns_every_input_error_together()
    {
        var funds = await FundScenario.Arrange(sql);

        Assert.Equal(
            ["Target amount must be greater than 0", "Due month must be between 1 and 12", "Due year must be between 2000 and 2100", "Recurrence must be one of: None, Yearly"],
            Messages(await Set(funds.Me, new(funds.Seguro, -5m, 1999, 13, "monthly", null, null, null))));
        Assert.Equal(
            ["Target amount can have at most 2 decimal places", "Due month must not be before the start month"],
            Messages(await Set(funds.Me, new(funds.Seguro, 1.001m, 2027, 2, "Yearly", null, null, null))));
        Assert.Equal(
            ["Target amount is required", "Start month must be between 1 and 12", "Recurrence must be one of: None, Yearly"],
            Messages(await Set(funds.Me, new(funds.Seguro, null, 2027, 12, null, 2027, 0, null))));
    }

    [Fact]
    public async Task Sets_a_target_only_on_a_sinking_fund_that_is_not_archived_in_a_budget_the_caller_edits()
    {
        var funds = await FundScenario.Arrange(sql);
        var viewer = await TestBudgets.Member(sql, funds.Budget, BudgetRole.Viewer);
        var stranger = await TestUsers.Create(sql);
        SetTargetInput Navidad(int subCategoryId) => new(subCategoryId, 800m, 2027, 12, "None", null, null, null);

        Assert.Equal("Luz is not a sinking fund", Assert.Single(Messages(await Set(funds.Me, Navidad(funds.Luz)))));
        Assert.Equal("SubCategory Viejo is archived", Assert.Single(Messages(await Set(funds.Me, Navidad(funds.Viejo)))));
        Assert.IsType<NotFoundError>(Assert.Single((await Set(funds.Me, Navidad(int.MaxValue))).Errors));
        Assert.Equal("SubCategory does not exist", Assert.IsType<NotFoundError>(Assert.Single((await Set(stranger, Navidad(funds.Navidad))).Errors)).Message);
        Assert.IsType<ForbiddenError>(Assert.Single((await Set(viewer, Navidad(funds.Navidad))).Errors));
        Assert.Equal(0, await Targets(funds.Navidad));
    }

    [Fact]
    public async Task Replacing_or_deleting_names_the_version_read()
    {
        var funds = await FundScenario.Arrange(sql);
        var input = new SetTargetInput(funds.Navidad, 800m, 2027, 12, "None", null, null, null);
        await Set(funds.Me, input);

        Assert.IsType<PreconditionRequiredError>(Assert.Single((await Set(funds.Me, input)).Errors));
        Assert.Equal("Sinking-fund target was changed by someone else", Assert.IsType<PreconditionFailedError>(Assert.Single((await Set(funds.Me, input with { IfMatch = "1" })).Errors)).Message);
        Assert.IsType<PreconditionFailedError>(Assert.Single((await Delete(funds.Me, new(funds.Navidad, "1"))).Errors));
        Assert.Equal(1, await Targets(funds.Navidad));
    }

    [Fact]
    public async Task Deletes_the_active_cycle_even_of_an_archived_fund_and_then_there_is_none()
    {
        var funds = await FundScenario.Arrange(sql);
        var target = (await Set(funds.Me, new(funds.Navidad, 800m, 2027, 12, "None", null, null, null))).Value;
        await TestCategories.ArchiveSubCategory(sql, funds.Navidad);

        Assert.True((await Delete(funds.Me, new(funds.Navidad, target.RowVersion))).IsSuccess);

        Assert.Equal("Sinking-fund target does not exist", Assert.IsType<NotFoundError>(Assert.Single((await FundScenario.RetrieveTarget(sql, funds.Me, funds.Navidad)).Errors)).Message);
        Assert.IsType<NotFoundError>(Assert.Single((await Delete(funds.Me, new(funds.Navidad, target.RowVersion))).Errors));
        Assert.Equal("SubCategory does not exist", Assert.Single((await FundScenario.RetrieveTarget(sql, await TestUsers.Create(sql), funds.Navidad)).Errors).Message);
        Assert.Equal(0, await Targets(funds.Navidad));
    }

    private static List<string> Messages(Result<FundTarget> result) => [.. result.Errors.Select(e => e.Message)];

    private Task<Result<FundTarget>> Set(int userId, SetTargetInput input) =>
        Run(sql, userId, (db, access, balances) => new SetTargetService(db, access, balances, Today).Handle(input, CancellationToken.None));

    private Task<Result> Delete(int userId, DeleteTargetInput input) =>
        Run(sql, userId, (db, access, _) => new DeleteTargetService(db, access).Handle(input, CancellationToken.None));

    private async Task<int> Targets(int subCategoryId)
    {
        await using var db = sql.CreateContext(new());
        return await db.SinkingFundTargets.IgnoreQueryFilters().CountAsync(t => t.SubCategoryId == subCategoryId && t.Status != EntityStatus.Deleted);
    }
}
