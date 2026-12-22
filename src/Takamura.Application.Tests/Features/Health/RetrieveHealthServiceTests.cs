using FluentResults;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Features.Bills;
using Takamura.Application.Features.Categories;
using Takamura.Application.Features.Health;
using Takamura.Application.Features.Health.Retrieve;
using Takamura.Application.Features.SinkingFunds;
using Takamura.Application.Features.SinkingFunds.RetrieveProgress;
using Takamura.Application.Tests.Features.ScheduledBills;
using static Takamura.Application.Tests.TestServices;

namespace Takamura.Application.Tests.Features.Health;

// UC-038: GET api/budgets/{id}/health?year&month.
[Collection(SqlServerTests.Name)]
public sealed class RetrieveHealthServiceTests(SqlServerFixture sql) : IAsyncLifetime
{
    // NoStaleRates reads the universal rate table (DEC-017).
    public async Task InitializeAsync() => await TestRates.Clear(sql);

    public async Task DisposeAsync() => await TestRates.Clear(sql);

    [Fact]
    public async Task A_closed_month_with_nothing_overspent_behind_paused_or_stale_is_healthy()
    {
        var (me, budget) = await OwnBudget(sql);
        var (_, subs) = await TestCategories.Create(sql, me, budget, "Hogar", 1, ("Luz", SubCategoryType.Regular));
        await TestMoney.PoolEntry(sql, me, budget, "2027-02-01", 100);
        await TestMoney.MonthBudget(sql, me, budget, 2027, 2, 100, closed: true);
        await TestMoney.Allocation(sql, me, budget, subs[0], 2027, 2, 100);
        await TestMoney.Bill(sql, me, budget, "2027-02-10", (subs[0], 60m));

        var health = (await Health(me, new(budget, 2027, 2))).Value;

        Assert.Equal(("2027-02", true), (health.Month, health.Ok));
        Assert.Equal(
            [(HealthCode.MonthClosed, "2027-02 is closed"), (HealthCode.NoOverspending, "No envelope is overspent"), (HealthCode.SinkingFundsOnTrack, "Every fund is on track"),
             (HealthCode.PaidFromFund, "Every cycle closed this month was paid from its fund"), (HealthCode.SchedulesHealthy, "No scheduled bill is paused"),
             (HealthCode.NoStaleRates, "Every bill in córdobas has a recent rate")],
            health.Checks.Select(c => (c.Code, c.Detail)));
        Assert.All(health.Checks, c => Assert.True(c.Ok && c.Items.Count == 0));
    }

    [Fact]
    public async Task Lists_what_needs_attention_in_each_failing_check()
    {
        var plan = await Arrange();

        var health = (await Health(plan.Me, new(plan.Budget))).Value;
        var checks = health.Checks.ToDictionary(c => c.Code);

        Assert.Equal(("2027-03", false), (health.Month, health.Ok));
        Assert.All(health.Checks, c => Assert.False(c.Ok));
        Is(checks[HealthCode.MonthClosed], "2027-03 is open with $200.00 unassigned", new HealthItem(plan.March, "2027-03", 200m));
        Is(checks[HealthCode.NoOverspending], "2 envelopes are overspent", new HealthItem(plan.Luz, "Luz", 40m), new HealthItem(plan.Navidad, "Navidad", 30m));
        Is(checks[HealthCode.SinkingFundsOnTrack], "2 funds are behind or overdue", new HealthItem(plan.Seguro, "Seguro", 1200m), new HealthItem(plan.Navidad, "Navidad", 50m));
        Is(checks[HealthCode.PaidFromFund], "1 cycle closed this month overspent its fund", new HealthItem(plan.Cycle, "Navidad", 30m));
        Is(checks[HealthCode.SchedulesHealthy], "1 scheduled bill is paused", new HealthItem(plan.Schedule, "Claro", null));
        Is(checks[HealthCode.NoStaleRates], "1 bill in córdobas has no rate or a stale one", new HealthItem(plan.Stale, "Casa Pellas", 365m));
    }

    [Fact]
    public async Task A_month_with_no_budget_fails_and_bad_input_or_strangers_are_refused()
    {
        var (me, budget) = await OwnBudget(sql);

        var empty = (await Health(me, new(budget, 2027, 5))).Value;

        Assert.Equal((false, "2027-05 has no month budget"), (empty.Checks[0].Ok, empty.Checks[0].Detail));
        Assert.Equal("Year and month go together", Assert.Single((await Health(me, new(budget, 2027, null))).Errors).Message);
        Assert.IsType<NotFoundError>(Assert.Single((await Health(await TestUsers.Create(sql), new(budget))).Errors));
    }

    private sealed record Plan(int Me, int Budget, int Luz, int Seguro, int Navidad, int March, int Cycle, int Schedule, int Stale);

    // March 2027, today: Luz got 100 of a 300 month budget and spent 130 plus a bill in córdobas worth 10 with a January rate (stale);
    // Seguro (1 200 by June) got nothing; Navidad's cycle got 50 in January, paid 80 and was closed in March; Claro's schedule is paused.
    private async Task<Plan> Arrange()
    {
        var (me, budget) = await OwnBudget(sql);
        var (_, home) = await TestCategories.Create(sql, me, budget, "Hogar", 1, ("Luz", SubCategoryType.Regular));
        var (_, funds) = await TestCategories.Create(sql, me, budget, "Fondos", 2, ("Seguro", SubCategoryType.SinkingFund), ("Navidad", SubCategoryType.SinkingFund));
        await TestMoney.Month(sql, me, budget, 2027, 1, (funds[1], 50));
        await TestMoney.PoolEntry(sql, me, budget, "2027-03-01", 300);
        var march = await TestMoney.MonthBudget(sql, me, budget, 2027, 3, 300);
        await TestMoney.Allocation(sql, me, budget, home[0], 2027, 3, 100);
        await TestMoney.Bill(sql, me, budget, "2027-03-05", (home[0], 130m));
        await TestMoney.Bill(sql, me, budget, "2027-03-10", (funds[1], 80m));
        await TestRates.Add(sql, "2027-01-02", 36.5m);
        var stale = await TestMoney.Bill(sql, me, budget, "2027-03-11", "Casa Pellas", Currency.NIO, (home[0], 365m));
        int cycle;
        await using (var db = sql.CreateContext(TestUsers.SignedIn(me)))
        {
            db.SinkingFundTargets.Add(SinkingFundTarget.Create(budget, funds[0], 1200, new YearMonth(2027, 1), new YearMonth(2027, 6), Recurrence.None));
            var navidad = db.SinkingFundTargets.Add(SinkingFundTarget.Create(budget, funds[1], 100, new YearMonth(2027, 1), new YearMonth(2027, 3), Recurrence.None)).Entity;
            await db.SaveChangesAsync();
            cycle = navidad.Id;
            await db.Database.ExecuteSqlAsync($"UPDATE SinkingFundTargets SET State = 'Closed', ClosedYear = 2027, ClosedMonth = 3 WHERE Id = {cycle}");
        }

        var schedule = await new Schedules(sql, me, budget, home[0], home[0]).Created(new Schedules(sql, me, budget, home[0], home[0]).Claro());
        await using (var db = sql.CreateContext(TestUsers.SignedIn(me)))
        {
            await db.Database.ExecuteSqlAsync($"UPDATE ScheduledBills SET LastError = 'Budget is archived' WHERE Id = {schedule.Id}");
        }

        return new Plan(me, budget, home[0], funds[0], funds[1], march, cycle, schedule.Id, stale);
    }

    private static void Is(HealthCheck check, string detail, params HealthItem[] items)
    {
        Assert.Equal(detail, check.Detail);
        Assert.Equal(items, check.Items);
    }

    private Task<Result<MonthHealth>> Health(int userId, RetrieveHealthInput input) =>
        Run(sql, userId, (db, access, balances) =>
            new RetrieveHealthService(db, access, balances, new RetrieveProgressService(db, access, balances, Today), Today).Handle(input, CancellationToken.None));
}
