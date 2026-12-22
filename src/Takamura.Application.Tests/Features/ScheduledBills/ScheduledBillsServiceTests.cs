using Takamura.Application.Common;
using Takamura.Application.Features.Bills;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Features.ScheduledBills;
using Takamura.Application.Features.Users;

namespace Takamura.Application.Tests.Features.ScheduledBills;

// UC-030 define: POST / GET api/budgets/{id}/scheduled-bills, GET / PATCH / DELETE api/scheduled-bills/{id}.
[Collection(SqlServerTests.Name)]
public sealed class ScheduledBillsServiceTests(SqlServerFixture sql)
{
    [Fact]
    public async Task Defines_a_schedule_from_today_or_its_start_and_reads_it_back()
    {
        var plan = await Schedules.Arrange(sql);

        var claro = await plan.Created(plan.Claro());
        var rent = await plan.Created(plan.Claro(day: 0, start: "2027-01-01") with { Merchant = "Alquiler" }, today: "2027-02-03");
        var later = await plan.Created(plan.Claro(day: 10, start: "2027-05-20", end: "2027-12-31") with { Merchant = "Netflix", Currency = "nio" });
        var list = (await plan.List()).Value;
        var one = (await plan.Retrieve(claro.Id)).Value;

        Assert.Equal((TestMoney.Day("2027-01-10"), ScheduleState.Active, (string?)null, 42.5m, Currency.USD), (claro.NextDate, claro.State, claro.LastError, claro.OriginalTotal, claro.Currency));
        Assert.Equal([(1, plan.Internet, "Internet", "Fibra", (decimal?)null, 30m), (2, plan.Luz, "Luz", null, 2m, 12.5m)], claro.Lines.Select(l => (l.Position, l.SubCategoryId, l.SubCategory, l.Description, l.Quantity, l.Amount)));
        Assert.Equal(new Author(plan.Me, "Ana"), claro.Author);
        Assert.Equal(TestMoney.Day("2027-02-28"), rent.NextDate);
        Assert.Equal((TestMoney.Day("2027-06-10"), Currency.NIO), (later.NextDate, later.Currency));
        Assert.Equal(["Claro", "Netflix", "Alquiler"], list.Select(s => s.Merchant).OrderBy(m => m == "Alquiler"));
        Assert.Equal(claro with { Lines = one.Lines }, one);
        Assert.Equal(claro.Lines, one.Lines);
    }

    [Fact]
    public async Task Rejects_a_bad_body_with_every_error_together()
    {
        var plan = await Schedules.Arrange(sql);
        await TestCategories.ArchiveSubCategory(sql, plan.Luz);
        var bad = Schedules.Empty with { Description = "x", Currency = "EUR", Lines = [new BillLineInput(plan.Internet, 0m, null, null)], DayOfMonth = 29 };

        var errors = (await plan.Create(bad)).Errors.Select(e => e.Message);
        var backwards = await plan.Create(plan.Claro(start: "2027-03-01", end: "2027-02-01"));
        var archived = await plan.Create(plan.Claro());

        Assert.Equal(["Merchant is required", "Currency must be USD or NIO", "Amount must be greater than 0 on line 1", "Day of month must be between 0 and 28", "Start date is required"], errors);
        Assert.Equal("End date must be on or after the start date", Assert.Single(backwards.Errors).Message);
        Assert.Equal("SubCategory Luz is archived on line 2", Assert.Single(archived.Errors).Message);
    }

    [Fact]
    public async Task Only_editors_of_an_active_budget_define_and_only_members_see_schedules()
    {
        var plan = await Schedules.Arrange(sql);
        var claro = await plan.Created(plan.Claro());
        var viewer = await TestBudgets.Member(sql, plan.Budget, BudgetRole.Viewer);
        var stranger = await TestUsers.Create(sql);

        var byViewer = await plan.Create(plan.Claro(), userId: viewer);
        var seen = await plan.List(viewer);
        var hidden = await plan.Retrieve(claro.Id, stranger);
        var changedByStranger = await plan.Change(claro.Id, Schedules.Empty, claro.RowVersion, userId: stranger);
        await TestBudgets.Archive(sql, plan.Budget);
        var whileArchived = await plan.Create(plan.Claro());

        Assert.IsType<ForbiddenError>(Assert.Single(byViewer.Errors));
        Assert.Single(seen.Value);
        Assert.Equal("Scheduled bill does not exist", Assert.IsType<NotFoundError>(Assert.Single(hidden.Errors)).Message);
        Assert.IsType<NotFoundError>(Assert.Single(changedByStranger.Errors));
        Assert.Equal("Budget is archived", Assert.Single(whileArchived.Errors).Message);
    }

    [Fact]
    public async Task Changing_keeps_what_is_left_out_recalculates_the_next_date_and_needs_the_version_read()
    {
        var plan = await Schedules.Arrange(sql);
        var claro = await plan.Created(plan.Claro());

        var changed = (await plan.Change(claro.Id, Schedules.Empty with { DayOfMonth = 20, Lines = [new BillLineInput(plan.Internet, 35m, null, null)] }, claro.RowVersion, today: "2027-02-25")).Value;
        var stale = await plan.Change(claro.Id, Schedules.Empty with { Merchant = "Tigo" }, claro.RowVersion);
        var missing = await plan.Change(claro.Id, Schedules.Empty, null);
        var invalid = await plan.Change(claro.Id, Schedules.Empty with { EndDate = TestMoney.Day("2026-12-31") }, changed.RowVersion);

        Assert.Equal(("Claro", 20, TestMoney.Day("2027-03-20"), 35m), (changed.Merchant, changed.DayOfMonth, changed.NextDate, changed.OriginalTotal));
        Assert.Null(Assert.Single(changed.Lines).Description);
        Assert.IsType<PreconditionFailedError>(Assert.Single(stale.Errors));
        Assert.IsType<PreconditionRequiredError>(Assert.Single(missing.Errors));
        Assert.Equal("End date must be on or after the start date", Assert.Single(invalid.Errors).Message);
    }

    [Fact]
    public async Task Changing_the_bill_fields_and_the_start_keeps_the_lines_and_the_day()
    {
        var plan = await Schedules.Arrange(sql);
        var claro = await plan.Created(plan.Claro(end: "2027-12-31"));

        var changed = (await plan.Change(claro.Id, Schedules.Empty with { Description = "Plan hogar", Currency = "NIO", StartDate = TestMoney.Day("2027-04-01") }, claro.RowVersion)).Value;

        Assert.Equal(("Claro", "Plan hogar", Currency.NIO, 10, TestMoney.Day("2027-04-10"), TestMoney.Day("2027-12-31")), (changed.Merchant, changed.Description, changed.Currency, changed.DayOfMonth, changed.NextDate, changed.EndDate));
        Assert.Equal(claro.Lines, changed.Lines);
    }

    [Fact]
    public async Task Deleting_stops_the_schedule_and_keeps_the_bills_it_created()
    {
        var plan = await Schedules.Arrange(sql);
        var claro = await plan.Created(plan.Claro());
        await plan.RunDue("2027-01-10");
        var current = (await plan.Retrieve(claro.Id)).Value;

        var deleted = await plan.Delete(claro.Id, current.RowVersion);
        await plan.RunDue("2027-02-10");

        Assert.True(deleted.IsSuccess);
        Assert.IsType<NotFoundError>(Assert.Single((await plan.Retrieve(claro.Id)).Errors));
        Assert.Single(await plan.Bills(claro.Id));
    }
}
