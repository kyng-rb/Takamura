using FluentResults;
using Takamura.Application.Common;
using Takamura.Application.Features.Bills;
using Takamura.Application.Features.Bills.Create;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Features.Categories;
using static Takamura.Application.Tests.TestServices;

namespace Takamura.Application.Tests.Features.Bills;

// UC-025: POST api/budgets/{id}/bills { date, merchant, description, currency?, lines: [{ subCategoryId, amount, description?, quantity? }] }.
[Collection(SqlServerTests.Name)]
public sealed class CreateBillServiceTests(SqlServerFixture sql)
{
    [Fact]
    public async Task Records_a_bill_with_its_lines_in_order()
    {
        var plan = await Plan();
        await TestMoney.Allocation(sql, plan.Me, plan.Budget, plan.Comida, 2027, 2, 10m);
        await TestMoney.Allocation(sql, plan.Me, plan.Budget, plan.Luz, 2027, 2, 50m);

        var bill = (await Create(plan, Line(plan.Comida, 3.5m, " Leche ", 2m), Line(plan.Comida, 4m), Line(plan.Luz, 40.25m))).Value;

        Assert.Equal((new DateOnly(2027, 2, 10), "La Colonia", "Compras", Currency.USD), (bill.Date, bill.Merchant, bill.Description, bill.Currency));
        Assert.Equal((47.75m, 47.75m), (bill.OriginalTotal, bill.Total));
        Assert.Equal(
            [(1, plan.Comida, "Comida", "Leche", 2m, 3.5m, 3.5m), (2, plan.Comida, "Comida", null, null, 4m, 4m), (3, plan.Luz, "Luz", null, null, 40.25m, 40.25m)],
            bill.Lines.Select(l => (l.Position, l.SubCategoryId, l.SubCategory, l.Description, l.Quantity, l.OriginalAmount, l.Amount)));
        Assert.Equal(await TestMoney.Version<Bill>(sql, bill.Id), bill.RowVersion);
        Assert.Empty(bill.Warnings);
    }

    [Fact]
    public async Task Returns_every_input_error_together_naming_the_line()
    {
        var plan = await Plan();

        var result = await Create(plan, new CreateBillInput(
            plan.Budget, null, " ", new string('a', 101), "EUR",
            [new(null, 1m, null, null), new(plan.Luz, 0m, new string('b', 101), 0m), new(plan.Luz, 1.001m, null, 1.0001m)]));

        Assert.Equal(
            [
                "Date is required", "Merchant is required", "Description must be at most 100 characters", "Currency must be USD or NIO",
                "SubCategory id is required on line 1", "Amount must be greater than 0 on line 2", "Description must be at most 100 characters on line 2",
                "Quantity must be greater than 0 on line 2", "Amount can have at most 2 decimal places on line 3", "Quantity can have at most 3 decimal places on line 3",
            ],
            result.Errors.Select(e => e.Message));
    }

    [Fact]
    public async Task Needs_between_1_and_100_lines()
    {
        var plan = await Plan();

        Assert.Equal("A bill needs at least 1 line", Assert.Single((await Create(plan)).Errors).Message);
        Assert.Equal("A bill can have at most 100 lines", Assert.Single((await Create(plan, [.. Enumerable.Repeat(Line(plan.Luz, 1m), 101)])).Errors).Message);
        Assert.Equal(100, (await Create(plan, [.. Enumerable.Repeat(Line(plan.Luz, 1m), 100)])).Value.Lines.Count);
    }

    [Fact]
    public async Task Every_line_goes_to_an_active_envelope_of_this_budget()
    {
        var plan = await Plan();
        var other = await Plan();
        await TestCategories.ArchiveSubCategory(sql, plan.Luz);

        var result = await Create(plan, Line(plan.Comida, 1m), Line(other.Luz, 1m), Line(plan.Luz, 1m));

        Assert.Equal(["SubCategory does not exist on line 2", "SubCategory Luz is archived on line 3"], result.Errors.Select(e => e.Message));
    }

    [Fact]
    public async Task A_bill_in_cordobas_needs_a_rate_on_or_before_its_date()
    {
        var plan = await Plan();

        var result = await Create(plan, new CreateBillInput(plan.Budget, new DateOnly(2027, 1, 15), "Pali", "Compras", "nio", [new(plan.Comida, 100m, null, null)]));

        Assert.Equal("Exchange rate on or before 2027-01-15 does not exist", Assert.Single(result.Errors).Message);
    }

    [Fact]
    public async Task Warns_once_per_envelope_left_overspent()
    {
        var plan = await Plan();
        await TestMoney.Allocation(sql, plan.Me, plan.Budget, plan.Comida, 2027, 2, 10m);

        var bill = (await Create(plan, Line(plan.Comida, 20m), Line(plan.Comida, 8.5m), Line(plan.Luz, 1m))).Value;

        Assert.Equal(["Comida is overspent by $18.50 in 2027-02", "Luz is overspent by $1.00 in 2027-02"], bill.Warnings);
    }

    [Fact]
    public async Task Only_editors_record_bills()
    {
        var plan = await Plan();
        var viewer = await TestUsers.Create(sql);
        await TestBudgets.AddMember(sql, plan.Budget, viewer, BudgetRole.Viewer);

        Assert.IsType<ForbiddenError>(Assert.Single((await Create(plan with { Me = viewer }, Line(plan.Luz, 1m))).Errors));
        Assert.IsType<NotFoundError>(Assert.Single((await Create(plan with { Me = await TestUsers.Create(sql) }, Line(plan.Luz, 1m))).Errors));
    }

    private sealed record Planned(int Me, int Budget, int Luz, int Comida);

    private async Task<Planned> Plan()
    {
        var (me, budget) = await OwnBudget(sql);
        var (_, subs) = await TestCategories.Create(sql, me, budget, "Casa", 1, ("Luz", SubCategoryType.Regular), ("Comida", SubCategoryType.Regular));
        return new Planned(me, budget, subs[0], subs[1]);
    }

    private static BillLineInput Line(int subCategoryId, decimal amount, string? description = null, decimal? quantity = null) =>
        new(subCategoryId, amount, description, quantity);

    private Task<Result<CreatedBill>> Create(Planned plan, params BillLineInput[] lines) =>
        Create(plan, new CreateBillInput(plan.Budget, new DateOnly(2027, 2, 10), " La Colonia ", "Compras", null, lines));

    private Task<Result<CreatedBill>> Create(Planned plan, CreateBillInput input) =>
        Run(sql, plan.Me, (db, access, balances) => new CreateBillService(db, access, balances, Today).Handle(input, CancellationToken.None));
}
