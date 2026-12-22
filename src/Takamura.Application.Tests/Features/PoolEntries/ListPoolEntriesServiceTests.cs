using FluentResults;
using Takamura.Application.Common;
using Takamura.Application.Features.PoolEntries;
using Takamura.Application.Features.PoolEntries.List;
using Takamura.Application.Features.PoolEntries.Retrieve;
using static Takamura.Application.Tests.TestServices;

namespace Takamura.Application.Tests.Features.PoolEntries;

// UC-017: GET api/budgets/{id}/pool-entries?from&to&direction&page&pageSize and GET api/pool-entries/{poolEntryId}.
[Collection(SqlServerTests.Name)]
public sealed class ListPoolEntriesServiceTests(SqlServerFixture sql)
{
    [Fact]
    public async Task Lists_newest_first_with_totals_of_every_match_and_who_recorded_each()
    {
        var me = await TestUsers.Create(sql, displayName: "Ana");
        var budget = await TestBudgets.Create(sql, me, "Casa");
        await TestMoney.PoolEntry(sql, me, budget, "2027-01-10", 1000m, "Enero");
        var deleted = await TestMoney.PoolEntry(sql, me, budget, "2027-01-11", 5m, "Borrada");
        await TestMoney.PoolEntry(sql, me, budget, "2027-02-10", -100m, "Préstamo");
        var last = await TestMoney.PoolEntry(sql, me, budget, "2027-02-10", 300m, "Devolución");
        await TestMoney.Delete<PoolEntry>(sql, deleted);

        var page = (await List(me, new ListPoolEntriesInput(budget, PageSize: 2))).Value;

        Assert.Equal(["Devolución", "Préstamo"], page.Items.Select(i => i.Description));
        Assert.Equal((3, 1300m, 100m, "USD"), (page.TotalCount, page.TotalIn, page.TotalOut, page.Currency));
        Assert.Equal((last, me, "Ana"), (page.Items[0].Id, page.Items[0].CreatedBy?.UserId, page.Items[0].CreatedBy?.DisplayName));
        Assert.Equal(["Enero"], (await List(me, new ListPoolEntriesInput(budget, Page: 2, PageSize: 2))).Value.Items.Select(i => i.Description));
    }

    [Fact]
    public async Task Filters_by_dates_and_direction()
    {
        var (me, budget) = await OwnBudget(sql);
        await TestMoney.PoolEntry(sql, me, budget, "2027-01-10", 1000m, "Enero");
        await TestMoney.PoolEntry(sql, me, budget, "2027-02-10", -100m, "Préstamo");
        await TestMoney.PoolEntry(sql, me, budget, "2027-02-20", 300m, "Devolución");

        var february = (await List(me, new ListPoolEntriesInput(budget, new DateOnly(2027, 2, 10), new DateOnly(2027, 2, 20)))).Value;
        var outs = (await List(me, new ListPoolEntriesInput(budget, Direction: "OUT"))).Value;
        var ins = (await List(me, new ListPoolEntriesInput(budget, Direction: "in"))).Value;

        Assert.Equal(["Devolución", "Préstamo"], february.Items.Select(i => i.Description));
        Assert.Equal(["Préstamo"], outs.Items.Select(i => i.Description));
        Assert.Equal((0m, 100m), (outs.TotalIn, outs.TotalOut));
        Assert.Equal(2, ins.TotalCount);
    }

    public static TheoryData<ListPoolEntriesInput, string> InvalidFilters => new()
    {
        { new(0, Direction: "sideways"), "Direction must be one of: in, out" },
        { new(0, new DateOnly(2027, 2, 2), new DateOnly(2027, 2, 1)), "From must be less than or equal to To" },
        { new(0, Page: 0), "Page must be greater than 0" },
        { new(0, PageSize: 0), "Page size must be between 1 and 200" },
        { new(0, PageSize: 201), "Page size must be between 1 and 200" },
    };

    [Theory]
    [MemberData(nameof(InvalidFilters))]
    public async Task Rejects_invalid_filters(ListPoolEntriesInput input, string error)
    {
        var (me, budget) = await OwnBudget(sql);

        Assert.Equal(error, Assert.Single((await List(me, input with { BudgetId = budget })).Errors).Message);
    }

    [Fact]
    public async Task A_stranger_sees_neither_the_list_nor_an_entry()
    {
        var (me, budget) = await OwnBudget(sql);
        var entry = await TestMoney.PoolEntry(sql, me, budget, "2027-01-10", 1000m);
        var stranger = await TestUsers.Create(sql);

        Assert.IsType<NotFoundError>(Assert.Single((await List(stranger, new ListPoolEntriesInput(budget))).Errors));
        Assert.Equal("Pool entry does not exist", Assert.IsType<NotFoundError>(Assert.Single((await Retrieve(stranger, entry)).Errors)).Message);
        Assert.Equal((entry, 1000m), ((await Retrieve(me, entry)).Value.Id, (await Retrieve(me, entry)).Value.Amount));
    }

    private Task<Result<PoolEntryList>> List(int userId, ListPoolEntriesInput input) =>
        Run(sql, userId, (db, access, _) => new ListPoolEntriesService(db, access).Handle(input, CancellationToken.None));

    private Task<Result<PoolEntryOutput>> Retrieve(int userId, int entryId) =>
        Run(sql, userId, (db, _, _) => new RetrievePoolEntryService(db).Handle(new RetrievePoolEntryInput(entryId), CancellationToken.None));
}
