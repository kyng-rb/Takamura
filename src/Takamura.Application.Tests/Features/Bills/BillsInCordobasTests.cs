using Takamura.Application.Features.Bills;
using Takamura.Application.Features.Bills.Create;
using Takamura.Application.Features.Bills.Retrieve;
using Takamura.Application.Features.Categories;
using static Takamura.Application.Tests.TestServices;

namespace Takamura.Application.Tests.Features.Bills;

// UC-025 with stored rates (UC-007, DEC-022): a bill in córdobas converts with the rate in force on its date, on every read.
[Collection(SqlServerTests.Name)]
public sealed class BillsInCordobasTests(SqlServerFixture sql) : IAsyncLifetime
{
    public async Task InitializeAsync() => await TestRates.Clear(sql);

    public async Task DisposeAsync() => await TestRates.Clear(sql);

    [Fact]
    public async Task A_bill_in_cordobas_converts_with_the_rate_in_force_and_warns_when_that_rate_is_over_31_days_old()
    {
        var (me, budget, sub) = await Arrange();
        await TestRates.Add(sql, "2027-01-01", 36.62m);

        var recent = (await Create(me, budget, "2027-02-01", sub, 732.40m)).Value;
        var old = (await Create(me, budget, "2027-02-02", sub, 366.20m)).Value;

        Assert.Equal((732.40m, 20.00m), (recent.OriginalTotal, recent.Total));
        Assert.DoesNotContain(recent.Warnings, w => w.StartsWith("Exchange rate", StringComparison.Ordinal));
        Assert.Equal(10.00m, old.Total);
        Assert.Contains("Exchange rate from 2027-01-01 is more than 31 days old on 2027-02-02", old.Warnings);
    }

    [Fact]
    public async Task Correcting_a_rate_converts_bills_already_saved_and_deleting_it_leaves_them_with_no_rate()
    {
        var (me, budget, sub) = await Arrange();
        await TestRates.Add(sql, "2027-01-01", 36.62m);
        var bill = (await Create(me, budget, "2027-01-10", sub, 366.20m)).Value.Id;
        await TestRates.Clear(sql);
        await TestRates.Add(sql, "2027-01-01", 18.31m);

        var corrected = (await Retrieve(me, bill)).Value;
        await TestRates.Clear(sql);
        var missing = (await Retrieve(me, bill)).Value;

        Assert.Equal((20.00m, false), (corrected.Total, corrected.MissingRate));
        Assert.Equal((null, true), (missing.Total, missing.MissingRate));
    }

    private async Task<(int Me, int Budget, int Sub)> Arrange()
    {
        var (me, budget) = await OwnBudget(sql);
        var (_, subs) = await TestCategories.Create(sql, me, budget, "Comida", 1, ("Super", SubCategoryType.Regular));
        await TestMoney.Month(sql, me, budget, 2027, 1, (subs[0], 100));
        await TestMoney.Month(sql, me, budget, 2027, 2, (subs[0], 100));
        return (me, budget, subs[0]);
    }

    private Task<FluentResults.Result<RecordedBill>> Create(int me, int budget, string date, int sub, decimal amount) =>
        Run(sql, me, (db, access, balances) => new CreateBillService(db, access, balances, Today).Handle(
            new CreateBillInput(budget, new BillBody(DateOnly.Parse(date, System.Globalization.CultureInfo.InvariantCulture), "Pali", "Compras", "NIO", [new BillLineInput(sub, amount, null, null)])),
            CancellationToken.None));

    private Task<FluentResults.Result<BillDetail>> Retrieve(int me, int bill) =>
        Run(sql, me, (db, _, _) => new RetrieveBillService(db).Handle(new RetrieveBillInput(bill), CancellationToken.None));
}
