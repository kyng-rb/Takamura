using FluentResults;
using Takamura.Application.Common;
using Takamura.Application.Features.Allocations;
using Takamura.Application.Features.Allocations.Delete;
using Takamura.Application.Features.Allocations.List;
using Takamura.Application.Features.Allocations.Retrieve;
using Takamura.Application.Features.Categories;
using static Takamura.Application.Tests.TestServices;

namespace Takamura.Application.Tests.Features.Allocations;

// UC-024 (GET api/budgets/{id}/allocations) and UC-020 (GET and DELETE api/allocations/{allocationId}).
[Collection(SqlServerTests.Name)]
public sealed class ListAllocationsServiceTests(SqlServerFixture sql)
{
    [Fact]
    public async Task Lists_a_month_in_tree_order_with_its_totals()
    {
        var plan = await Plan();

        var february = (await List(plan.Me, new ListAllocationsInput(plan.Budget, 2027, 2))).Value;

        Assert.Equal(["Luz", "Agua", "Navidad"], february.Allocations.Select(a => a.SubCategory));
        Assert.Equal((AllocationType.Saving, SubCategoryType.SinkingFund, "Ahorro"), (february.Allocations[2].Type, february.Allocations[2].SubCategoryType, february.Allocations[2].Category));
        Assert.Equal((350m, 1200m, 850m, "USD"), (february.Allocated, february.MonthBudget, february.LeftToAssign, february.Currency));
    }

    [Fact]
    public async Task Without_a_month_lists_the_whole_year_and_filters_narrow_it()
    {
        var plan = await Plan();

        var year = (await List(plan.Me, new ListAllocationsInput(plan.Budget, 2027))).Value;
        var funds = (await List(plan.Me, new ListAllocationsInput(plan.Budget, 2027, Type: "sinkingfund"))).Value;
        var casa = (await List(plan.Me, new ListAllocationsInput(plan.Budget, 2027, CategoryId: plan.Casa))).Value;
        var luz = (await List(plan.Me, new ListAllocationsInput(plan.Budget, 2027, SubCategoryId: plan.Luz))).Value;

        Assert.Equal([(2, "Luz"), (2, "Agua"), (2, "Navidad"), (3, "Luz")], year.Allocations.Select(a => (a.Month, a.SubCategory)));
        Assert.Null(year.Allocated);
        Assert.Equal(["Navidad"], funds.Allocations.Select(a => a.SubCategory));
        Assert.Equal(3, casa.Allocations.Count);
        Assert.Equal([2, 3], luz.Allocations.Select(a => a.Month));
    }

    [Fact]
    public async Task Include_empty_lists_every_active_envelope_without_an_allocation()
    {
        var plan = await Plan();

        var march = (await List(plan.Me, new ListAllocationsInput(plan.Budget, 2027, 3, IncludeEmpty: true))).Value;

        Assert.Equal([("Luz", 30m), ("Agua", 0m), ("Navidad", 0m)], march.Allocations.Select(a => (a.SubCategory, a.Amount)));
        Assert.Equal((null, null, null), (march.Allocations[1].Id, march.Allocations[1].Description, march.Allocations[1].RowVersion));
    }

    [Theory]
    [InlineData(null, null, null, false, "Year is required")]
    [InlineData(1999, null, null, false, "Year must be between 2000 and 2100")]
    [InlineData(2027, 13, null, false, "Month must be between 1 and 12")]
    [InlineData(2027, null, "Income", false, "Type must be one of: Regular, Saving, SinkingFund")]
    [InlineData(2027, null, null, true, "Include empty needs year and month")]
    public async Task Rejects_invalid_filters(int? year, int? month, string? type, bool includeEmpty, string error)
    {
        var plan = await Plan();

        var result = await List(plan.Me, new ListAllocationsInput(plan.Budget, year, month, Type: type, IncludeEmpty: includeEmpty));

        Assert.Equal(error, Assert.Single(result.Errors).Message);
    }

    [Fact]
    public async Task Reads_one_allocation_with_its_version_and_deletes_it_in_an_open_month()
    {
        var plan = await Plan();

        var luz = (await Retrieve(plan.Me, plan.FebruaryLuz)).Value;
        var deleted = await Delete(plan.Me, plan.FebruaryLuz, luz.RowVersion);

        Assert.Equal((2027, 2, plan.Luz, 100m, AllocationType.Outcome), (luz.Year, luz.Month, luz.SubCategoryId, luz.Amount, luz.Type));
        Assert.True(deleted.IsSuccess);
        Assert.Equal("Allocation does not exist", Assert.IsType<NotFoundError>(Assert.Single((await Retrieve(plan.Me, plan.FebruaryLuz)).Errors)).Message);
    }

    [Fact]
    public async Task An_allocation_of_a_closed_month_is_not_deleted_alone()
    {
        var plan = await Plan();
        await TestMoney.MonthBudget(sql, plan.Me, plan.Budget, 2027, 4, 10m, closed: true);
        var april = await TestMoney.Allocation(sql, plan.Me, plan.Budget, plan.Luz, 2027, 4, 10m);

        var result = await Delete(plan.Me, april, await TestMoney.Version<Allocation>(sql, april));

        Assert.Equal("2027-04 is closed", Assert.Single(result.Errors).Message);
        Assert.IsType<PreconditionRequiredError>(Assert.Single((await Delete(plan.Me, april, null)).Errors));
    }

    private sealed record Planned(int Me, int Budget, int Casa, int Luz, int FebruaryLuz);

    // Casa: Luz, Agua (and Gas, archived). Ahorro: Navidad. February: Luz 100, Agua 50, Navidad 200 of 1,200. March: Luz 30.
    private async Task<Planned> Plan()
    {
        var (me, budget) = await OwnBudget(sql);
        var (casa, subs) = await TestCategories.Create(sql, me, budget, "Casa", 1, ("Luz", SubCategoryType.Regular), ("Agua", SubCategoryType.Regular), ("Gas", SubCategoryType.Regular));
        var (_, ahorro) = await TestCategories.Create(sql, me, budget, "Ahorro", 2, ("Navidad", SubCategoryType.SinkingFund));
        await TestCategories.ArchiveSubCategory(sql, subs[2]);
        await TestMoney.PoolEntry(sql, me, budget, "2027-01-10", 5000m);
        await TestMoney.MonthBudget(sql, me, budget, 2027, 2, 1200m);
        await TestMoney.MonthBudget(sql, me, budget, 2027, 3, 100m);
        await TestMoney.Allocation(sql, me, budget, ahorro[0], 2027, 2, 200m);
        await TestMoney.Allocation(sql, me, budget, subs[1], 2027, 2, 50m);
        var luz = await TestMoney.Allocation(sql, me, budget, subs[0], 2027, 2, 100m);
        await TestMoney.Allocation(sql, me, budget, subs[0], 2027, 3, 30m);
        return new Planned(me, budget, casa, subs[0], luz);
    }

    private Task<Result<AllocationList>> List(int userId, ListAllocationsInput input) =>
        Run(sql, userId, (db, access, _) => new ListAllocationsService(db, access).Handle(input, CancellationToken.None));

    private Task<Result<AllocationDetail>> Retrieve(int userId, int allocationId) =>
        Run(sql, userId, (db, _, _) => new RetrieveAllocationService(db).Handle(new RetrieveAllocationInput(allocationId), CancellationToken.None));

    private Task<Result> Delete(int userId, int allocationId, string? ifMatch) =>
        Run(sql, userId, (db, access, _) => new DeleteAllocationService(db, access).Handle(new DeleteAllocationInput(allocationId, ifMatch), CancellationToken.None));
}
