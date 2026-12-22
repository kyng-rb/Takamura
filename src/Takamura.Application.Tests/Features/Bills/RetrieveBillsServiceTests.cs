using FluentResults;
using Takamura.Application.Common;
using Takamura.Application.Features.Bills;
using Takamura.Application.Features.Bills.List;
using Takamura.Application.Features.Bills.ListMerchants;
using Takamura.Application.Features.Bills.Retrieve;
using Takamura.Application.Features.Categories;
using static Takamura.Application.Tests.TestServices;

namespace Takamura.Application.Tests.Features.Bills;

// UC-029: GET api/budgets/{id}/bills, GET api/bills/{billId}, GET api/budgets/{id}/merchants.
[Collection(SqlServerTests.Name)]
public sealed class RetrieveBillsServiceTests(SqlServerFixture sql)
{
    [Fact]
    public async Task Shows_a_bill_with_its_lines_and_what_each_envelope_and_category_got()
    {
        var data = await Bills();

        var bill = (await Detail(data.Me, data.Supermarket)).Value;

        Assert.Equal(("La Colonia", "USD", Currency.USD, 62m, 62m, false), (bill.Merchant, bill.Currency, bill.OriginalCurrency, bill.OriginalTotal, bill.Total, bill.MissingRate));
        Assert.Equal((data.Me, "Ana"), (bill.CreatedBy!.UserId, bill.CreatedBy.DisplayName));
        Assert.Equal([(1, "Comida", "Casa", 12m), (2, "Luz", "Casa", 40m), (3, "Comida", "Casa", 10m)], bill.Lines.Select(l => (l.Position, l.SubCategory, l.Category, l.Amount!.Value)));
        Assert.Equal([("Luz", 40m), ("Comida", 22m)], bill.BySubCategory.Select(s => (s.SubCategory, s.Amount!.Value)));
        Assert.Equal([("Casa", 62m)], bill.ByCategory.Select(c => (c.Category, c.Amount!.Value)));
        Assert.Equal(await TestMoney.Version<Bill>(sql, data.Supermarket), bill.RowVersion);
    }

    [Fact]
    public async Task A_bill_in_cordobas_without_a_rate_has_no_dollar_amounts()
    {
        var data = await Bills();

        var bill = (await Detail(data.Me, data.Cordobas)).Value;

        Assert.Equal((Currency.NIO, 365m, null, true), (bill.OriginalCurrency, bill.OriginalTotal, bill.Total, bill.MissingRate));
        Assert.Null(bill.Lines[0].Amount);
        Assert.Equal("Bill does not exist", Assert.IsType<NotFoundError>(Assert.Single((await Detail(await TestUsers.Create(sql), data.Supermarket)).Errors)).Message);
    }

    [Fact]
    public async Task Lists_newest_first_and_spent_covers_every_match()
    {
        var data = await Bills();

        var page = (await List(data.Me, new ListBillsInput(data.Budget, PageSize: 2))).Value;

        Assert.Equal([data.Cordobas, data.Gas], page.Items.Select(i => i.Id));
        Assert.Equal((4, 2, 112m, "USD"), (page.TotalCount, page.PageSize, page.Spent, page.Currency));
        Assert.Equal((null, true, 1), (page.Items[0].Total, page.Items[0].MissingRate, page.Items[0].LineCount));
        Assert.Equal(("Ana", 25m, 25m), (page.Items[1].CreatedBy!.DisplayName, page.Items[1].Total, page.Items[1].Amount));
    }

    [Fact]
    public async Task A_category_filter_keeps_bills_with_a_matching_line_and_counts_only_those_lines()
    {
        var data = await Bills();

        var luz = (await List(data.Me, new ListBillsInput(data.Budget, SubCategoryId: data.Luz))).Value;
        var transporte = (await List(data.Me, new ListBillsInput(data.Budget, CategoryId: data.Transporte))).Value;

        Assert.Equal([(data.Supermarket, 62m, 40m)], luz.Items.Select(i => (i.Id, i.Total!.Value, i.Amount!.Value)));
        Assert.Equal(40m, luz.Spent);
        Assert.Equal([data.Gas, data.Old], transporte.Items.Select(i => i.Id));
    }

    [Fact]
    public async Task Filters_by_header_and_searches_lines_too()
    {
        var data = await Bills();

        Assert.Equal([data.Gas, data.Old], await Ids(data, new ListBillsInput(data.Budget, Merchant: "puma")));
        Assert.Equal([data.Supermarket], await Ids(data, new ListBillsInput(data.Budget, Search: "LECHE")));
        Assert.Equal([data.Gas, data.Supermarket], await Ids(data, new ListBillsInput(data.Budget, From: new DateOnly(2027, 2, 1), To: new DateOnly(2027, 2, 28))));
        Assert.Equal([data.Cordobas], await Ids(data, new ListBillsInput(data.Budget, OriginalCurrency: "nio")));
        Assert.Equal(4, (await List(data.Me, new ListBillsInput(data.Budget, CreatedBy: data.Me))).Value.TotalCount);
    }

    public static TheoryData<ListBillsInput, string> InvalidFilters => new()
    {
        { new(0, From: new DateOnly(2027, 2, 2), To: new DateOnly(2027, 2, 1)), "From must be less than or equal to To" },
        { new(0, Merchant: new string('a', 101)), "Merchant must be at most 100 characters" },
        { new(0, Search: new string('a', 101)), "Search must be at most 100 characters" },
        { new(0, OriginalCurrency: "EUR"), "Original currency must be USD or NIO" },
        { new(0, Page: 0), "Page must be greater than 0" },
        { new(0, CreatedBy: int.MaxValue), "Member does not exist" },
        { new(0, CategoryId: int.MaxValue), "Category does not exist" },
        { new(0, SubCategoryId: int.MaxValue), "SubCategory does not exist" },
    };

    [Theory]
    [MemberData(nameof(InvalidFilters))]
    public async Task Rejects_invalid_filters(ListBillsInput input, string error)
    {
        var data = await Bills();

        Assert.Equal(error, Assert.Single((await List(data.Me, input with { BudgetId = data.Budget })).Errors).Message);
    }

    [Fact]
    public async Task Merchants_are_grouped_ignoring_case_most_used_first_as_last_written()
    {
        var data = await Bills();

        var merchants = (await Merchants(data, null)).Value.Items;
        var searched = (await Merchants(data, "COL")).Value.Items;

        Assert.Equal([("Puma Bello Horizonte", 2, new DateOnly(2027, 2, 20)), ("Pali", 1, new DateOnly(2027, 3, 1)), ("La Colonia", 1, new DateOnly(2027, 2, 10))], merchants.Select(m => (m.Merchant, m.BillCount, m.LastUsed)));
        Assert.Equal(["La Colonia"], searched.Select(m => m.Merchant));
        Assert.Equal("Search must be at most 100 characters", Assert.Single((await Merchants(data, new string('a', 101))).Errors).Message);
    }

    private sealed record Data(int Me, int Budget, int Luz, int Transporte, int Supermarket, int Gas, int Old, int Cordobas);

    // La Colonia (2027-02-10): Comida 12 "Leche", Luz 40, Comida 10. Puma (2027-02-20): Gasolina 25.
    // PUMA BELLO HORIZONTE (2027-01-05): Gasolina 25. Pali (2027-03-01), córdobas: Comida 365.
    private async Task<Data> Bills()
    {
        var me = await TestUsers.Create(sql, displayName: "Ana");
        var budget = await TestBudgets.Create(sql, me, "Casa");
        var (_, casa) = await TestCategories.Create(sql, me, budget, "Casa", 1, ("Comida", SubCategoryType.Regular), ("Luz", SubCategoryType.Regular));
        var (transporte, gasolina) = await TestCategories.Create(sql, me, budget, "Transporte", 2, ("Gasolina", SubCategoryType.Regular));
        var old = await TestMoney.Bill(sql, me, budget, "2027-01-05", "PUMA BELLO HORIZONTE", Currency.USD, (gasolina[0], 25m));
        int supermarket;
        await using (var db = sql.CreateContext(TestUsers.SignedIn(me)))
        {
            var bill = Bill.Create(budget, new DateOnly(2027, 2, 10), "La Colonia", "Compras", Currency.USD, [new(casa[0], 12m, "Leche", 2m), new(casa[1], 40m, null, null), new(casa[0], 10m, null, null)]);
            db.Bills.Add(bill);
            await db.SaveChangesAsync();
            supermarket = bill.Id;
        }

        var gas = await TestMoney.Bill(sql, me, budget, "2027-02-20", "Puma Bello Horizonte", Currency.USD, (gasolina[0], 25m));
        var cordobas = await TestMoney.Bill(sql, me, budget, "2027-03-01", "Pali", Currency.NIO, (casa[0], 365m));
        return new Data(me, budget, casa[1], transporte, supermarket, gas, old, cordobas);
    }

    private async Task<int[]> Ids(Data data, ListBillsInput input) => [.. (await List(data.Me, input)).Value.Items.Select(i => i.Id)];

    private Task<Result<BillDetail>> Detail(int userId, int billId) =>
        Run(sql, userId, (db, _, _) => new RetrieveBillService(db).Handle(new RetrieveBillInput(billId), CancellationToken.None));

    private Task<Result<BillList>> List(int userId, ListBillsInput input) =>
        Run(sql, userId, (db, access, _) => new ListBillsService(db, access).Handle(input, CancellationToken.None));

    private Task<Result<MerchantList>> Merchants(Data data, string? search) =>
        Run(sql, data.Me, (db, access, _) => new ListMerchantsService(db, access).Handle(new ListMerchantsInput(data.Budget, search), CancellationToken.None));
}
