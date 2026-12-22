using FluentResults;
using Takamura.Application.Common;
using Takamura.Application.Features.Bills;
using Takamura.Application.Features.Bills.Change;
using Takamura.Application.Features.Bills.Delete;
using Takamura.Application.Features.Bills.List;
using Takamura.Application.Features.Bills.Retrieve;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Features.Categories;
using static Takamura.Application.Tests.TestServices;

namespace Takamura.Application.Tests.Features.Bills;

// UC-026: PUT api/bills/{billId} (the body of UC-025) and DELETE api/bills/{billId}, both with If-Match.
[Collection(SqlServerTests.Name)]
public sealed class ChangeBillServiceTests(SqlServerFixture sql)
{
    [Fact]
    public async Task Replaces_the_whole_bill_and_its_lines()
    {
        var plan = await Plan();
        var bill = (await Change(plan, Input(plan, Line(plan.Luz, 7m, "Foco")) with { Body = new(new DateOnly(2027, 3, 1), " Pali ", "Compras", null, [Line(plan.Luz, 7m, "Foco")]) })).Value;
        var read = (await Run(sql, plan.Me, (db, _, _) => new RetrieveBillService(db).Handle(new RetrieveBillInput(plan.Bill), CancellationToken.None))).Value;

        Assert.Equal((plan.Bill, new DateOnly(2027, 3, 1), "Pali", 7m), (bill.Id, bill.Date, bill.Merchant, bill.Total));
        Assert.Equal([(1, plan.Luz, "Luz", "Foco", 7m)], bill.Lines.Select(l => (l.Position, l.SubCategoryId, l.SubCategory, l.Description, l.Amount)));
        Assert.NotEqual(plan.Version, bill.RowVersion);
        Assert.Equal(bill.RowVersion, read.RowVersion);
        Assert.Equal([(1, "Foco", 7m)], read.Lines.Select(l => (l.Position, l.Description, l.OriginalAmount)));
    }

    [Fact]
    public async Task An_archived_subcategory_stays_only_on_a_bill_that_already_had_it()
    {
        var plan = await Plan();
        await TestCategories.ArchiveSubCategory(sql, plan.Luz);
        await TestCategories.ArchiveSubCategory(sql, plan.Agua);

        var kept = await Change(plan, Input(plan, Line(plan.Luz, 8m)));
        var added = await Change(plan, Input(plan, Line(plan.Luz, 8m), Line(plan.Agua, 1m)) with { IfMatch = kept.Value.RowVersion });

        Assert.True(kept.IsSuccess);
        Assert.Equal("SubCategory Agua is archived on line 2", Assert.Single(added.Errors).Message);
    }

    [Fact]
    public async Task Checks_the_body_as_when_recording()
    {
        var plan = await Plan();

        Assert.Equal("A bill needs at least 1 line", Assert.Single((await Change(plan, Input(plan))).Errors).Message);
        Assert.Equal("Exchange rate on or before 2027-02-10 does not exist", Assert.Single((await Change(plan, Input(plan, Line(plan.Luz, 1m)) with { Body = new(new DateOnly(2027, 2, 10), "La Colonia", "Compras", "NIO", [Line(plan.Luz, 1m)]) })).Errors).Message);
        Assert.Equal("SubCategory does not exist on line 1", Assert.Single((await Change(plan, Input(plan, Line(int.MaxValue, 1m)))).Errors).Message);
    }

    [Fact]
    public async Task Needs_the_version_it_read_and_a_bill_the_caller_can_see()
    {
        var plan = await Plan();
        var input = Input(plan, Line(plan.Luz, 1m));

        Assert.IsType<PreconditionRequiredError>(Assert.Single((await Change(plan, input with { IfMatch = null })).Errors));
        Assert.Equal("Bill was changed by someone else", Assert.IsType<PreconditionFailedError>(Assert.Single((await Change(plan, input with { IfMatch = "\"1\"" })).Errors)).Message);
        Assert.Equal("Bill does not exist", Assert.IsType<NotFoundError>(Assert.Single((await Change(plan, input with { BillId = int.MaxValue })).Errors)).Message);
        Assert.IsType<NotFoundError>(Assert.Single((await Change(plan with { Me = await TestUsers.Create(sql) }, input)).Errors));
    }

    [Fact]
    public async Task Warns_for_every_envelope_the_bill_now_overspends()
    {
        var plan = await Plan();
        await TestMoney.Allocation(sql, plan.Me, plan.Budget, plan.Luz, 2027, 2, 50m);

        var bill = (await Change(plan, Input(plan, Line(plan.Luz, 60m)))).Value;

        Assert.Equal(["Luz is overspent by $10.00 in 2027-02"], bill.Warnings);
    }

    [Fact]
    public async Task Deleting_takes_the_bill_and_its_lines_out_of_every_read()
    {
        var plan = await Plan();
        var viewer = await TestBudgets.Member(sql, plan.Budget, BudgetRole.Viewer);
        var forbidden = await Delete(plan with { Me = viewer }, plan.Version);
        var deleted = await Delete(plan, plan.Version);
        var again = await Delete(plan, plan.Version);
        var list = (await Run(sql, plan.Me, (db, access, _) => new ListBillsService(db, access).Handle(new ListBillsInput(plan.Budget), CancellationToken.None))).Value;

        Assert.IsType<ForbiddenError>(Assert.Single(forbidden.Errors));
        Assert.True(deleted.IsSuccess);
        Assert.Equal("Bill does not exist", Assert.Single(again.Errors).Message);
        Assert.Equal((0, 0m), (list.TotalCount, list.Spent));
    }

    private sealed record Planned(int Me, int Budget, int Luz, int Agua, int Bill, string Version);

    // A bill on 2027-02-10: Luz 10, Luz 5.
    private async Task<Planned> Plan()
    {
        var (me, budget) = await OwnBudget(sql);
        var (_, subs) = await TestCategories.Create(sql, me, budget, "Casa", 1, ("Luz", SubCategoryType.Regular), ("Agua", SubCategoryType.Regular));
        var bill = await TestMoney.Bill(sql, me, budget, "2027-02-10", (subs[0], 10m), (subs[0], 5m));
        return new Planned(me, budget, subs[0], subs[1], bill, await TestMoney.Version<Bill>(sql, bill));
    }

    private static BillLineInput Line(int subCategoryId, decimal amount, string? description = null) => new(subCategoryId, amount, description, null);

    private static ChangeBillInput Input(Planned plan, params BillLineInput[] lines) =>
        new(plan.Bill, new BillBody(new DateOnly(2027, 2, 10), "La Colonia", "Compras", null, lines), plan.Version);

    private Task<Result<RecordedBill>> Change(Planned plan, ChangeBillInput input) =>
        Run(sql, plan.Me, (db, access, balances) => new ChangeBillService(db, access, balances, Today).Handle(input, CancellationToken.None));

    private Task<Result> Delete(Planned plan, string version) =>
        Run(sql, plan.Me, (db, access, _) => new DeleteBillService(db, access).Handle(new DeleteBillInput(plan.Bill, version), CancellationToken.None));
}
