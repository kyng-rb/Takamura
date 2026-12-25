using Takamura.Application.Features.Bills;
using Takamura.Application.Features.Bills.Change;
using Takamura.Application.Features.ScheduledBills;
using static Takamura.Application.Tests.TestServices;

namespace Takamura.Application.Tests.Features.ScheduledBills;

// UC-030 run: every Active schedule due by today (GMT-6) records its bills, catching up after downtime, never twice.
// The runner sees every schedule in the database, so each test checks only its own schedules.
[Collection(SqlServerTests.Name)]
public sealed class ScheduledBillRunnerTests(SqlServerFixture sql)
{
    [Fact]
    public async Task Records_every_missed_bill_as_its_author_and_a_second_run_records_nothing()
    {
        var plan = await Schedules.Arrange(sql);
        var claro = await plan.Created(plan.Claro());

        await plan.RunDue("2027-03-15");
        await plan.RunDue("2027-03-15");
        var after = (await plan.Retrieve(claro.Id)).Value;

        Assert.Equal(
            [(TestMoney.Day("2027-01-10"), "Claro", (int?)plan.Me, 42.5m), (TestMoney.Day("2027-02-10"), "Claro", plan.Me, 42.5m), (TestMoney.Day("2027-03-10"), "Claro", plan.Me, 42.5m)],
            await plan.Bills(claro.Id));
        Assert.Equal((TestMoney.Day("2027-04-10"), ScheduleState.Active), (after.NextDate, after.State));
    }

    [Fact]
    public async Task Ends_after_its_end_date_and_does_not_run_before_the_day()
    {
        var plan = await Schedules.Arrange(sql);
        var claro = await plan.Created(plan.Claro(end: "2027-02-20"));

        await plan.RunDue("2027-01-09");
        var early = await plan.Bills(claro.Id);
        await plan.RunDue("2027-06-01");
        var after = (await plan.Retrieve(claro.Id)).Value;

        Assert.Empty(early);
        Assert.Equal([TestMoney.Day("2027-01-10"), TestMoney.Day("2027-02-10")], (await plan.Bills(claro.Id)).Select(b => b.Date));
        Assert.Equal((ScheduleState.Ended, TestMoney.Day("2027-03-10")), (after.State, after.NextDate));
    }

    [Fact]
    public async Task Pauses_with_the_reason_instead_of_recording_and_changing_it_resumes()
    {
        var removed = await Schedules.Arrange(sql);
        var editor = await TestBudgets.Member(sql, removed.Budget, Application.Features.Budgets.BudgetRole.Editor);
        var byEditor = await removed.Created(removed.Claro(), userId: editor);
        await TestBudgets.RemoveMember(sql, removed.Budget, editor);
        var archivedLine = await Schedules.Arrange(sql);
        var luz = await archivedLine.Created(archivedLine.Claro());
        await TestCategories.ArchiveSubCategory(sql, archivedLine.Luz);
        var cordobas = await Schedules.Arrange(sql);
        var nio = await cordobas.Created(cordobas.Claro(currency: "NIO"));
        await TestRates.Clear(sql);

        await removed.RunDue("2027-01-10");
        await archivedLine.RunDue("2027-01-10");
        await cordobas.RunDue("2027-01-10");
        var gone = (await removed.Retrieve(byEditor.Id)).Value;
        var paused = (await archivedLine.Retrieve(luz.Id)).Value;
        var noRate = (await cordobas.Retrieve(nio.Id)).Value;
        var resumed = (await archivedLine.Change(luz.Id, Schedules.Empty with { Lines = [new(archivedLine.Internet, 30m, null, null)] }, paused.RowVersion, today: "2027-01-12")).Value;

        Assert.Equal((ScheduleState.Paused, "The author is no longer an editor of this budget"), (gone.State, gone.LastError));
        Assert.Equal("SubCategory Luz is archived", paused.LastError);
        Assert.Equal((ScheduleState.Paused, "Exchange rate on or before 2027-01-10 does not exist"), (noRate.State, noRate.LastError));
        Assert.Empty(await removed.Bills(byEditor.Id));
        Assert.Empty(await archivedLine.Bills(luz.Id));
        Assert.Empty(await cordobas.Bills(nio.Id));
        Assert.Equal((ScheduleState.Active, (string?)null, TestMoney.Day("2027-02-10")), (resumed.State, resumed.LastError, resumed.NextDate));
    }

    // The first run takes what other tests left due, so the second counts only this schedule's.
    [Fact]
    public async Task Answers_how_many_bills_it_recorded()
    {
        var plan = await Schedules.Arrange(sql);
        await plan.RunDue("2027-03-15");
        await plan.Created(plan.Claro());

        Assert.Equal(3, await plan.RunDue("2027-03-15"));
        Assert.Equal(0, await plan.RunDue("2027-03-15"));
    }

    [Fact]
    public async Task Records_the_lines_in_their_order_on_an_end_date_that_is_also_its_first_day()
    {
        var plan = await Schedules.Arrange(sql);
        var claro = await plan.Created(plan.Claro(day: 28, start: "2027-01-28", end: "2027-01-28"));

        await plan.RunDue("2027-01-28");

        await using var db = sql.CreateContext(TestUsers.SignedIn(plan.Me));
        var lines = db.Bills.Where(b => b.ScheduledBillId == claro.Id).SelectMany(b => b.Lines).OrderBy(l => l.Position).Select(l => l.SubCategoryId).ToList();
        Assert.Equal([plan.Internet, plan.Luz], lines);
        Assert.Equal(ScheduleState.Ended, (await plan.Retrieve(claro.Id)).Value.State);
    }

    [Fact]
    public async Task With_several_envelopes_archived_it_names_the_first_by_name()
    {
        var plan = await Schedules.Arrange(sql);
        var claro = await plan.Created(plan.Claro());
        await TestCategories.ArchiveSubCategory(sql, plan.Luz);
        await TestCategories.ArchiveSubCategory(sql, plan.Internet);

        await plan.RunDue("2027-01-10");

        Assert.Equal("SubCategory Internet is archived", (await plan.Retrieve(claro.Id)).Value.LastError);
    }

    [Fact]
    public async Task Records_every_two_weeks_from_its_first_day()
    {
        var plan = await Schedules.Arrange(sql);
        var claro = await plan.Created(plan.Claro(start: "2027-01-08", frequency: "EveryTwoWeeks"));

        await plan.RunDue("2027-02-06");

        Assert.Equal([TestMoney.Day("2027-01-08"), TestMoney.Day("2027-01-22"), TestMoney.Day("2027-02-05")], (await plan.Bills(claro.Id)).Select(b => b.Date));
    }

    [Fact]
    public async Task One_that_happens_once_is_recorded_once_and_editing_it_later_does_not_bring_it_back()
    {
        var plan = await Schedules.Arrange(sql);
        var once = await plan.Created(plan.Claro(start: "2027-01-20", frequency: "Once"));

        await plan.RunDue("2027-01-19");
        var early = await plan.Bills(once.Id);
        await plan.RunDue("2027-02-01");
        var done = (await plan.Retrieve(once.Id)).Value;
        var edited = (await plan.Change(once.Id, Schedules.Empty with { Merchant = "Tigo" }, done.RowVersion, today: "2027-02-01")).Value;
        await plan.RunDue("2027-03-01");

        Assert.Empty(early);
        Assert.Equal((ScheduleState.Ended, ScheduleState.Ended), (done.State, edited.State));
        Assert.Equal(TestMoney.Day("2027-01-20"), Assert.Single(await plan.Bills(once.Id)).Date);
    }

    [Fact]
    public async Task One_that_happens_once_and_was_paused_is_recorded_on_its_day_when_it_resumes()
    {
        var plan = await Schedules.Arrange(sql);
        var once = await plan.Created(plan.Claro(start: "2027-01-20", frequency: "Once"));
        await TestCategories.ArchiveSubCategory(sql, plan.Luz);
        await plan.RunDue("2027-01-20");
        var paused = (await plan.Retrieve(once.Id)).Value;

        var resumed = (await plan.Change(once.Id, Schedules.Empty with { Lines = [new(plan.Internet, 30m, null, null)] }, paused.RowVersion, today: "2027-02-10")).Value;
        await plan.RunDue("2027-02-10");

        Assert.Equal((ScheduleState.Paused, ScheduleState.Active), (paused.State, resumed.State));
        Assert.Equal(TestMoney.Day("2027-01-20"), Assert.Single(await plan.Bills(once.Id)).Date);
    }

    [Fact]
    public async Task An_archived_budget_pauses_and_a_bill_already_recorded_for_the_day_is_not_recorded_again()
    {
        var archived = await Schedules.Arrange(sql);
        var rent = await archived.Created(archived.Claro());
        await TestBudgets.Archive(sql, archived.Budget);
        var plan = await Schedules.Arrange(sql);
        var claro = await plan.Created(plan.Claro());
        await plan.RunDue("2027-01-10");
        var current = (await plan.Retrieve(claro.Id)).Value;
        var rewound = (await plan.Change(claro.Id, Schedules.Empty with { Merchant = "Claro Nicaragua" }, current.RowVersion, today: "2027-01-10")).Value;

        await archived.RunDue("2027-01-10");
        await plan.RunDue("2027-01-10");

        Assert.Equal("Budget is archived", (await archived.Retrieve(rent.Id)).Value.LastError);
        Assert.Equal(TestMoney.Day("2027-01-10"), rewound.NextDate);
        Assert.Equal(TestMoney.Day("2027-02-10"), (await plan.Retrieve(claro.Id)).Value.NextDate);
        Assert.Single(await plan.Bills(claro.Id));
    }

    [Fact]
    public async Task A_recorded_bill_is_an_ordinary_bill_but_cannot_move_onto_a_day_its_schedule_already_has()
    {
        var plan = await Schedules.Arrange(sql);
        var claro = await plan.Created(plan.Claro());
        await plan.RunDue("2027-02-10");
        int february;
        await using (var db = sql.CreateContext(TestUsers.SignedIn(plan.Me)))
        {
            february = db.Bills.Single(b => b.ScheduledBillId == claro.Id && b.Date == TestMoney.Day("2027-02-10")).Id;
        }

        var version = await TestMoney.Version<Bill>(sql, february);
        var body = new BillBody(TestMoney.Day("2027-01-10"), "Claro", "Internet y teléfono", null, [new BillLineInput(plan.Internet, 31m, null, null)]);

        var moved = await Run(sql, plan.Me, (db, access, balances) => new ChangeBillService(db, access, balances, Today).Handle(new ChangeBillInput(february, body, version), CancellationToken.None));
        var corrected = await Run(sql, plan.Me, (db, access, balances) => new ChangeBillService(db, access, balances, Today).Handle(new ChangeBillInput(february, body with { Date = TestMoney.Day("2027-02-11") }, version), CancellationToken.None));

        Assert.Equal("The schedule that recorded this bill already has one on 2027-01-10", Assert.Single(moved.Errors).Message);
        Assert.Equal(31m, corrected.Value.OriginalTotal);
    }
}
