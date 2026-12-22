using FluentResults;
using Takamura.Application.Common;
using Takamura.Application.Features.Allocations;
using Takamura.Application.Features.Allocations.Assign;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Features.Categories;
using static Takamura.Application.Tests.TestServices;

namespace Takamura.Application.Tests.Features.Allocations;

// UC-019: PUT api/budgets/{id}/allocations { year, month, allocations: [{ subCategoryId, amount, description?, rowVersion? }] }.
[Collection(SqlServerTests.Name)]
public sealed class SetAllocationsServiceTests(SqlServerFixture sql)
{
    [Fact]
    public async Task Creates_replaces_and_removes_in_one_call()
    {
        var plan = await Plan();
        var luz = await TestMoney.Allocation(sql, plan.Me, plan.Budget, plan.Luz, 2027, 2, 100m);
        var agua = await TestMoney.Allocation(sql, plan.Me, plan.Budget, plan.Agua, 2027, 2, 50m);

        var result = (await Assign(plan, Item(plan.Comida, 300m, " Súper "), Item(plan.Luz, 120m, null, await Version(luz)), Item(plan.Agua, 0m, null, await Version(agua)))).Value;

        Assert.Equal((2027, 2, 780m, "USD"), (result.Year, result.Month, result.LeftToAssign, result.Currency));
        Assert.Equal(
            [(plan.Comida, 300m, "Súper", AllocationType.Outcome), (plan.Luz, 120m, null, AllocationType.Outcome), (plan.Agua, 0m, null, AllocationType.Outcome)],
            result.Allocations.Select(a => (a.SubCategoryId, a.Amount, a.Description, a.Type)));
        Assert.Equal(luz, result.Allocations[1].Id);
        Assert.Null(result.Allocations[2].Id);
        Assert.Empty(result.Warnings);
        await using var db = sql.CreateContext(TestUsers.SignedIn(plan.Me));
        Assert.Equal([plan.Luz, plan.Comida], db.Allocations.Where(a => a.BudgetId == plan.Budget).OrderBy(a => a.Amount).Select(a => a.SubCategoryId));
    }

    [Fact]
    public async Task Repeating_the_call_ends_in_the_same_state()
    {
        var plan = await Plan();
        var first = (await Assign(plan, Item(plan.Comida, 300m))).Value;

        var again = (await Assign(plan, Item(plan.Comida, 300m, rowVersion: first.Allocations[0].RowVersion))).Value;

        Assert.Equal((first.Allocations[0].Id, first.Allocations[0].RowVersion, 900m), (again.Allocations[0].Id, again.Allocations[0].RowVersion, again.LeftToAssign));
    }

    [Fact]
    public async Task Returns_every_input_error_together_naming_the_item()
    {
        var plan = await Plan();

        var result = await Run(sql, plan.Me, (db, access, balances) => new SetAllocationsService(db, access, balances).Handle(
            new SetAllocationsInput(plan.Budget, 1999, 13, [new(null, 1m, null, null), new(plan.Luz, -1m, new string('a', 101), null), new(plan.Agua, 1.001m, null, null)]),
            CancellationToken.None));

        Assert.Equal(
            [
                "Month must be between 1 and 12", "Year must be between 2000 and 2100", "SubCategory id is required on item 1",
                "Amount must not be negative on item 2", "Description must be at most 100 characters on item 2", "Amount can have at most 2 decimal places on item 3",
            ],
            result.Errors.Select(e => e.Message));
    }

    [Fact]
    public async Task Needs_between_1_and_100_items()
    {
        var plan = await Plan();

        Assert.Equal("At least 1 allocation is required", Assert.Single((await Assign(plan)).Errors).Message);
        Assert.Equal("At most 100 allocations can be sent at once", Assert.Single((await Assign(plan, [.. Enumerable.Repeat(Item(plan.Luz, 1m), 101)])).Errors).Message);
    }

    [Fact]
    public async Task Every_subcategory_must_be_once_and_in_this_budget()
    {
        var plan = await Plan();
        var other = await Plan();

        var twice = await Assign(plan, Item(plan.Luz, 1m), Item(plan.Luz, 2m));
        var foreign = await Assign(plan, Item(plan.Luz, 1m), Item(other.Luz, 2m));

        Assert.Equal("SubCategory Luz appears more than once", Assert.Single(twice.Errors).Message);
        Assert.Equal("SubCategory does not exist on item 2", Assert.Single(foreign.Errors).Message);
    }

    [Fact]
    public async Task An_archived_subcategory_gets_no_new_allocation_but_its_existing_one_can_be_corrected()
    {
        var plan = await Plan();
        var luz = await TestMoney.Allocation(sql, plan.Me, plan.Budget, plan.Luz, 2027, 2, 100m);
        await TestCategories.ArchiveSubCategory(sql, plan.Luz);
        await TestCategories.ArchiveSubCategory(sql, plan.Agua);

        var fresh = await Assign(plan, Item(plan.Agua, 10m));
        var corrected = await Assign(plan, Item(plan.Luz, 0m, rowVersion: await Version(luz)));

        Assert.Equal("SubCategory Agua is archived", Assert.Single(fresh.Errors).Message);
        Assert.True(corrected.IsSuccess);
    }

    [Fact]
    public async Task Replacing_needs_the_version_it_read()
    {
        var plan = await Plan();
        await TestMoney.Allocation(sql, plan.Me, plan.Budget, plan.Comida, 2027, 2, 100m);

        Assert.IsType<PreconditionRequiredError>(Assert.Single((await Assign(plan, Item(plan.Comida, 5m))).Errors));
        Assert.Equal("Allocation of Comida was changed by someone else", Assert.IsType<PreconditionFailedError>(Assert.Single((await Assign(plan, Item(plan.Comida, 5m, rowVersion: "1"))).Errors)).Message);
    }

    [Fact]
    public async Task Assigns_only_what_the_month_budget_has()
    {
        var plan = await Plan();

        var noBudget = await Assign(plan with { Month = 3 }, Item(plan.Luz, 1m));
        var over = await Assign(plan, Item(plan.Luz, 1000m), Item(plan.Comida, 250m));

        Assert.Equal("Set the budget for 2027-03 before assigning money", Assert.Single(noBudget.Errors).Message);
        Assert.Equal("Assignments for 2027-02 would exceed the month budget by $50.00", Assert.Single(over.Errors).Message);
    }

    [Fact]
    public async Task A_closed_month_only_reassigns_keeping_its_total()
    {
        var plan = await Plan(closed: true);
        var luz = await TestMoney.Allocation(sql, plan.Me, plan.Budget, plan.Luz, 2027, 2, 900m);
        var comida = await TestMoney.Allocation(sql, plan.Me, plan.Budget, plan.Comida, 2027, 2, 300m);

        var lowered = await Assign(plan, Item(plan.Luz, 850m, rowVersion: await Version(luz)));
        var moved = await Assign(plan, Item(plan.Luz, 850m, rowVersion: await Version(luz)), Item(plan.Comida, 350m, rowVersion: await Version(comida)));

        Assert.Equal("2027-02 is closed: assignments must still add up to $1,200.00 (now $1,150.00)", Assert.Single(lowered.Errors).Message);
        Assert.Equal(0m, moved.Value.LeftToAssign);
    }

    [Fact]
    public async Task Warns_when_a_lowered_envelope_is_left_overspent()
    {
        var plan = await Plan();
        var luz = await TestMoney.Allocation(sql, plan.Me, plan.Budget, plan.Luz, 2027, 2, 100m);
        await TestMoney.Bill(sql, plan.Me, plan.Budget, "2027-02-10", (plan.Luz, 62m));

        var result = (await Assign(plan, Item(plan.Luz, 50m, rowVersion: await Version(luz)), Item(plan.Comida, 10m))).Value;

        Assert.Equal(["Luz will be overspent by $12.00 in 2027-02"], result.Warnings);
    }

    [Fact]
    public async Task Only_editors_assign()
    {
        var plan = await Plan();
        var viewer = await TestUsers.Create(sql);
        await TestBudgets.AddMember(sql, plan.Budget, viewer, BudgetRole.Viewer);

        Assert.IsType<ForbiddenError>(Assert.Single((await Assign(plan with { Me = viewer }, Item(plan.Luz, 1m))).Errors));
        Assert.IsType<NotFoundError>(Assert.Single((await Assign(plan with { Me = await TestUsers.Create(sql) }, Item(plan.Luz, 1m))).Errors));
    }

    private sealed record Planned(int Me, int Budget, int Luz, int Comida, int Agua, int Month = 2);

    // 5,000 in the pool; February takes 1,200.
    private async Task<Planned> Plan(bool closed = false)
    {
        var (me, budget) = await OwnBudget(sql);
        var (_, subs) = await TestCategories.Create(sql, me, budget, "Casa", 1, ("Luz", SubCategoryType.Regular), ("Comida", SubCategoryType.Regular), ("Agua", SubCategoryType.Regular));
        await TestMoney.PoolEntry(sql, me, budget, "2027-01-10", 5000m);
        await TestMoney.MonthBudget(sql, me, budget, 2027, 2, 1200m, closed);
        return new Planned(me, budget, subs[0], subs[1], subs[2]);
    }

    private static AllocationItem Item(int subCategoryId, decimal amount, string? description = null, string? rowVersion = null) =>
        new(subCategoryId, amount, description, rowVersion);

    private Task<string> Version(int allocationId) => TestMoney.Version<Allocation>(sql, allocationId);

    private Task<Result<AssignedMonth>> Assign(Planned plan, params AllocationItem[] items) =>
        Run(sql, plan.Me, (db, access, balances) => new SetAllocationsService(db, access, balances)
            .Handle(new SetAllocationsInput(plan.Budget, 2027, plan.Month, items), CancellationToken.None));
}
