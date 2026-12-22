using FluentResults;
using Takamura.Application.Common;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Features.PoolEntries;
using Takamura.Application.Features.PoolEntries.Create;
using static Takamura.Application.Tests.TestServices;

namespace Takamura.Application.Tests.Features.PoolEntries;

// UC-017: POST api/budgets/{id}/pool-entries { date, description, amount }, positive in and negative out.
[Collection(SqlServerTests.Name)]
public sealed class CreatePoolEntryServiceTests(SqlServerFixture sql)
{
    [Fact]
    public async Task Records_money_in_and_money_out()
    {
        var (me, budget) = await OwnBudget(sql);

        var salary = (await Create(me, budget, "2027-02-28", " Salario febrero ", 1000m)).Value;
        var loan = (await Create(me, budget, "2027-03-01", "Préstamo a amigo", -100m)).Value;

        Assert.Equal((new DateOnly(2027, 2, 28), "Salario febrero", 1000m, "USD"), (salary.Date, salary.Description, salary.Amount, salary.Currency));
        Assert.Equal(-100m, loan.Amount);
        await using var db = sql.CreateContext(TestUsers.SignedIn(me));
        Assert.Equal(RowVersions.Format(db.PoolEntries.Single(e => e.Id == loan.Id).RowVersion), loan.RowVersion);
    }

    [Theory]
    [InlineData(null, "Salario", "1", "Date is required")]
    [InlineData("1999-12-31", "Salario", "1", "Date must be between 2000 and 2100")]
    [InlineData("2027-03-02", "Salario", "1", "Date must not be in the future")]
    [InlineData("2027-03-01", " ", "1", "Description is required")]
    [InlineData("2027-03-01", "Salario", null, "Amount is required")]
    [InlineData("2027-03-01", "Salario", "0", "Amount must not be 0")]
    [InlineData("2027-03-01", "Salario", "10.001", "Amount can have at most 2 decimal places")]
    public async Task Rejects_an_invalid_entry(string? date, string description, string? amount, string error)
    {
        var (me, budget) = await OwnBudget(sql);

        var result = await Create(me, budget, date, description, amount is null ? null : decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture));

        Assert.Equal(error, Assert.Single(result.Errors).Message);
    }

    [Fact]
    public async Task Returns_every_input_error_together()
    {
        var (me, budget) = await OwnBudget(sql);

        var result = await Create(me, budget, null, new string('a', 101), 0m);

        Assert.Equal(["Date is required", "Description must be at most 100 characters", "Amount must not be 0"], result.Errors.Select(e => e.Message));
    }

    [Fact]
    public async Task Money_out_cannot_take_more_than_the_pool_has()
    {
        var (me, budget) = await OwnBudget(sql);
        await TestMoney.PoolEntry(sql, me, budget, "2027-01-10", 60m);

        var result = await Create(me, budget, "2027-02-01", "Préstamo", -100m);

        Assert.Equal("Pool for 2027-02 would be -$40.00", Assert.Single(result.Errors).Message);
    }

    [Fact]
    public async Task Money_out_cannot_take_what_a_later_month_budget_already_took()
    {
        var (me, budget) = await OwnBudget(sql);
        await TestMoney.PoolEntry(sql, me, budget, "2027-01-10", 1000m);
        await TestMoney.MonthBudget(sql, me, budget, 2027, 3, 1000m);

        var result = await Create(me, budget, "2027-02-01", "Préstamo", -10m);

        Assert.Equal("Pool for 2027-03 would be -$10.00", Assert.Single(result.Errors).Message);
    }

    [Fact]
    public async Task Two_outflows_at_once_never_leave_the_pool_negative()
    {
        var (me, budget) = await OwnBudget(sql);
        await TestMoney.PoolEntry(sql, me, budget, "2027-01-10", 1000m);

        var results = await Task.WhenAll(Create(me, budget, "2027-02-01", "Uno", -600m), Create(me, budget, "2027-02-01", "Dos", -600m));

        Assert.Single(results, r => r.IsSuccess);
        Assert.Equal("Pool for 2027-02 would be -$200.00", Assert.Single(results.Single(r => r.IsFailed).Errors).Message);
    }

    [Fact]
    public async Task Only_editors_of_an_active_budget_record_money()
    {
        var (me, budget) = await OwnBudget(sql);
        var viewer = await TestUsers.Create(sql);
        await TestBudgets.AddMember(sql, budget, viewer, BudgetRole.Viewer);

        var asViewer = await Create(viewer, budget, "2027-02-01", "Salario", 10m);
        var asStranger = await Create(await TestUsers.Create(sql), budget, "2027-02-01", "Salario", 10m);
        await TestBudgets.Archive(sql, budget);
        var archived = await Create(me, budget, "2027-02-01", "Salario", 10m);

        Assert.IsType<ForbiddenError>(Assert.Single(asViewer.Errors));
        Assert.IsType<NotFoundError>(Assert.Single(asStranger.Errors));
        Assert.Equal("Budget is archived", Assert.Single(archived.Errors).Message);
    }

    private Task<Result<PoolEntryOutput>> Create(int userId, int budgetId, string? date, string? description, decimal? amount) =>
        Run(sql, userId, (db, access, balances) => new CreatePoolEntryService(db, access, balances, Today)
            .Handle(new CreatePoolEntryInput(budgetId, date is null ? null : TestMoney.Day(date), description, amount), CancellationToken.None));
}
