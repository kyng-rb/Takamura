using FluentResults;
using Takamura.Application.Features.Bills;
using Takamura.Application.Features.Bills.Change;
using Takamura.Application.Features.Bills.Create;
using Takamura.Application.Features.Categories;
using Takamura.Application.Features.Categories.ChangeSubCategory;
using Takamura.Application.Features.Categories.DeleteSubCategory;
using Takamura.Application.Features.SinkingFunds;
using Takamura.Application.Features.SinkingFunds.DeleteTarget;
using Takamura.Application.Features.SinkingFunds.SetTarget;
using static Takamura.Application.Tests.TestServices;

namespace Takamura.Application.Tests.Features.SinkingFunds;

// What a target changes elsewhere: the bill warning (UC-025, UC-037), the type change (UC-012) and deleting an envelope (UC-011). Today is 2027-03-01.
[Collection(SqlServerTests.Name)]
public sealed class FundRulesTests(SqlServerFixture sql)
{
    [Fact]
    public async Task A_bill_on_a_fund_whose_cycle_is_due_says_to_close_the_cycle()
    {
        var funds = await FundScenario.Arrange(sql);
        await TestMoney.Month(sql, funds.Me, funds.Budget, 2027, 2, (funds.Seguro, 500m), (funds.Navidad, 100m));
        await funds.Target(sql, new(funds.Seguro, 500m, 2027, 2, "Yearly", 2027, 1, null));
        await funds.Target(sql, new(funds.Navidad, 800m, 2027, 12, "None", 2027, 1, null));
        var body = new BillBody(new DateOnly(2027, 3, 1), "Assa", "Seguro", null, [new(funds.Seguro, 480m, null, null), new(funds.Navidad, 10m, null, null)]);

        var created = (await Run(sql, funds.Me, (db, access, balances) => new CreateBillService(db, access, balances, Today).Handle(new CreateBillInput(funds.Budget, body), CancellationToken.None))).Value;
        var changed = (await Run(sql, funds.Me, (db, access, balances) =>
            new ChangeBillService(db, access, balances, Today).Handle(new ChangeBillInput(created.Id, body, created.RowVersion), CancellationToken.None))).Value;

        Assert.Equal(["Seguro del carro is due; close the cycle after paying"], created.Warnings);
        Assert.Equal(created.Warnings, changed.Warnings);
    }

    [Fact]
    public async Task A_fund_with_an_active_target_keeps_its_type_until_the_target_is_removed()
    {
        var funds = await FundScenario.Arrange(sql);
        var target = await funds.Target(sql, new(funds.Navidad, 800m, 2027, 12, "None", null, null, null));

        var refused = await Classify(funds, funds.Navidad, "Saving");
        await Run(sql, funds.Me, (db, access, _) => new DeleteTargetService(db, access).Handle(new DeleteTargetInput(funds.Navidad, target.RowVersion), CancellationToken.None));
        var changed = await Classify(funds, funds.Navidad, "Saving");

        Assert.Equal("Remove the sinking-fund target of Navidad first", Assert.Single(refused.Errors).Message);
        Assert.Equal(SubCategoryType.Saving, changed.Value.Type);
        Assert.True((await Classify(funds, funds.Seguro, "Regular")).IsSuccess);
    }

    [Fact]
    public async Task An_envelope_with_a_target_has_records_and_is_archived_instead_of_deleted()
    {
        var funds = await FundScenario.Arrange(sql);
        await funds.Target(sql, new(funds.Navidad, 800m, 2027, 12, "None", null, null, null));

        var deleted = await Run(sql, funds.Me, async (db, access, _) =>
            await new DeleteSubCategoryService(db, access).Handle(new DeleteSubCategoryInput(funds.Navidad, await TestMoney.Version<SubCategory>(sql, funds.Navidad)), CancellationToken.None));

        Assert.Equal("SubCategory Navidad has records; archive it instead", Assert.Single(deleted.Errors).Message);
    }

    private async Task<Result<SubCategoryNode>> Classify(FundScenario funds, int subCategoryId, string type)
    {
        var version = await TestMoney.Version<SubCategory>(sql, subCategoryId);
        return await Run(sql, funds.Me, (db, access, balances) =>
            new ChangeSubCategoryService(db, access, balances, Today).Handle(new ChangeSubCategoryInput(subCategoryId, null, null, type, null, null, version), CancellationToken.None));
    }
}
