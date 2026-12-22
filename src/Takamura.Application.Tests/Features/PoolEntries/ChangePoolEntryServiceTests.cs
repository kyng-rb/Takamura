using FluentResults;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Features.PoolEntries;
using Takamura.Application.Features.PoolEntries.Change;
using Takamura.Application.Features.PoolEntries.Delete;
using static Takamura.Application.Tests.TestServices;

namespace Takamura.Application.Tests.Features.PoolEntries;

// UC-018: PATCH and DELETE api/pool-entries/{poolEntryId} with If-Match; the pool stays ≥ 0 from the earlier month on.
[Collection(SqlServerTests.Name)]
public sealed class ChangePoolEntryServiceTests(SqlServerFixture sql)
{
    [Fact]
    public async Task Changes_only_the_fields_sent_and_returns_the_new_version()
    {
        var (me, budget) = await OwnBudget(sql);
        var entry = await TestMoney.PoolEntry(sql, me, budget, "2027-01-10", 1000m);

        var changed = (await Change(me, entry, await Version(entry), amount: 1200m)).Value;

        Assert.Equal((new DateOnly(2027, 1, 10), "Salario", 1200m), (changed.Date, changed.Description, changed.Amount));
        Assert.Equal(await Version(entry), changed.RowVersion);
        var redated = (await Change(me, entry, changed.RowVersion, date: "2027-02-01", description: " Bono ")).Value;
        Assert.Equal((new DateOnly(2027, 2, 1), "Bono", 1200m), (redated.Date, redated.Description, redated.Amount));
    }

    [Fact]
    public async Task Moving_money_in_later_takes_it_out_of_the_months_between()
    {
        var (me, budget) = await OwnBudget(sql);
        var entry = await TestMoney.PoolEntry(sql, me, budget, "2027-01-10", 1000m);
        await TestMoney.MonthBudget(sql, me, budget, 2027, 2, 300m);

        var result = await Change(me, entry, await Version(entry), date: "2027-03-01");

        Assert.Equal("Pool for 2027-02 would be -$300.00", Assert.Single(result.Errors).Message);
    }

    [Fact]
    public async Task Changed_fields_are_checked_as_when_recorded()
    {
        var (me, budget) = await OwnBudget(sql);
        var entry = await TestMoney.PoolEntry(sql, me, budget, "2027-01-10", 1000m);

        var result = await Change(me, entry, await Version(entry), date: "2027-03-02", amount: 0m);

        Assert.Equal(["Date must not be in the future", "Amount must not be 0"], result.Errors.Select(e => e.Message));
    }

    [Fact]
    public async Task Needs_the_version_it_read()
    {
        var (me, budget) = await OwnBudget(sql);
        var entry = await TestMoney.PoolEntry(sql, me, budget, "2027-01-10", 1000m);

        Assert.IsType<PreconditionRequiredError>(Assert.Single((await Change(me, entry, null, amount: 5m)).Errors));
        Assert.Equal("Pool entry was changed by someone else", Assert.IsType<PreconditionFailedError>(Assert.Single((await Change(me, entry, "1", amount: 5m)).Errors)).Message);
        Assert.IsType<PreconditionRequiredError>(Assert.Single((await Delete(me, entry, null)).Errors));
    }

    [Fact]
    public async Task Deleting_takes_the_entry_out_of_the_pool()
    {
        var (me, budget) = await OwnBudget(sql);
        var salary = await TestMoney.PoolEntry(sql, me, budget, "2027-01-10", 1000m);
        var loan = await TestMoney.PoolEntry(sql, me, budget, "2027-01-11", -100m);
        await TestMoney.MonthBudget(sql, me, budget, 2027, 2, 950m);

        var deleteLoan = await Delete(me, loan, await Version(loan));
        var deleteSalary = await Delete(me, salary, await Version(salary));

        Assert.True(deleteLoan.IsSuccess);
        Assert.Equal("Pool for 2027-02 would be -$950.00", Assert.Single(deleteSalary.Errors).Message);
        await using var db = sql.CreateContext(TestUsers.SignedIn(me));
        Assert.Equal([salary], db.PoolEntries.Where(e => e.BudgetId == budget).Select(e => e.Id));
    }

    [Fact]
    public async Task Only_editors_change_an_entry_they_can_see()
    {
        var (me, budget) = await OwnBudget(sql);
        var entry = await TestMoney.PoolEntry(sql, me, budget, "2027-01-10", 1000m);
        var viewer = await TestUsers.Create(sql);
        await TestBudgets.AddMember(sql, budget, viewer, BudgetRole.Viewer);

        Assert.IsType<ForbiddenError>(Assert.Single((await Change(viewer, entry, await Version(entry), amount: 5m)).Errors));
        Assert.Equal("Pool entry does not exist", Assert.Single((await Delete(await TestUsers.Create(sql), entry, "1")).Errors).Message);
        Assert.IsType<NotFoundError>(Assert.Single((await Change(me, int.MaxValue, "1", amount: 5m)).Errors));
    }

    private async Task<string> Version(int entryId)
    {
        await using var db = sql.CreateContext(new());
        return RowVersions.Format(db.PoolEntries.IgnoreQueryFilters().Single(e => e.Id == entryId).RowVersion);
    }

    private Task<Result<PoolEntryOutput>> Change(int userId, int entryId, string? ifMatch, string? date = null, string? description = null, decimal? amount = null) =>
        Run(sql, userId, (db, access, balances) => new ChangePoolEntryService(db, access, balances, Today)
            .Handle(new ChangePoolEntryInput(entryId, date is null ? null : TestMoney.Day(date), description, amount, ifMatch), CancellationToken.None));

    private Task<Result> Delete(int userId, int entryId, string? ifMatch) =>
        Run(sql, userId, (db, access, balances) => new DeletePoolEntryService(db, access, balances)
            .Handle(new DeletePoolEntryInput(entryId, ifMatch), CancellationToken.None));
}
