using System.Text.Json;
using FluentResults;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Features.Bills;
using Takamura.Application.Features.Bills.Change;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Features.Categories;
using Takamura.Application.Features.History;
using Takamura.Application.Features.History.Retrieve;
using Takamura.Application.Infrastructure.Database;
using static Takamura.Application.Tests.TestServices;

namespace Takamura.Application.Tests.Features.History;

// UC-041: every write leaves an AuditEntry in its transaction; GET api/budgets/{id}/history reads them, newest first.
[Collection(SqlServerTests.Name)]
public sealed class HistoryServiceTests(SqlServerFixture sql)
{
    [Fact]
    public async Task Creating_changing_and_deleting_leave_who_and_what_newest_first()
    {
        var zoe = await TestUsers.Create(sql, "Zoe");
        var budget = await TestBudgets.Create(sql, zoe, "Casa");
        var ana = await TestBudgets.Member(sql, budget, BudgetRole.Editor);
        var entry = await TestMoney.PoolEntry(sql, zoe, budget, "2027-01-05", 100, "Salario");
        await As(zoe, async db => (await db.Budgets.SingleAsync(b => b.Id == budget)).Rename("Hogar"));
        await As(ana, async db => db.Remove(await db.PoolEntries.SingleAsync(e => e.Id == entry)));

        var all = (await History(zoe, new(budget))).Value;
        var entries = (await History(zoe, new(budget, Entity: "poolentry", EntityId: entry))).Value;

        Assert.Equal(
            [("PoolEntry", AuditAction.Deleted, "Ana"), ("Budget", AuditAction.Updated, "Zoe"), ("PoolEntry", AuditAction.Created, "Zoe"), ("Member", AuditAction.Created, "Zoe"), ("Budget", AuditAction.Created, "Zoe")],
            all.Items.Select(i => (i.Entity, i.Action, i.User!.DisplayName)));
        Assert.Equal(5, all.TotalCount);
        var renamed = all.Items[1].Changes;
        Assert.Equal(["Casa", "Hogar"], renamed.GetProperty("title").EnumerateArray().Select(v => v.GetString()));
        Assert.False(renamed.TryGetProperty("lastUpdateAt", out _));
        Assert.Equal([AuditAction.Deleted, AuditAction.Created], entries.Items.Select(i => i.Action));
        Assert.All(entries.Items, i => Assert.Equal(("Salario", 100m, entry), (i.Changes.GetProperty("description").GetString(), i.Changes.GetProperty("amount").GetDecimal(), i.EntityId)));
        Assert.False(entries.Items[1].Changes.TryGetProperty("rowVersion", out _));
    }

    [Fact]
    public async Task A_corrected_bill_shows_its_lines_before_and_after()
    {
        var (me, budget) = await OwnBudget(sql);
        var (_, subs) = await TestCategories.Create(sql, me, budget, "Comida", 1, ("Super", SubCategoryType.Regular), ("Mercado", SubCategoryType.Regular));
        await TestMoney.Month(sql, me, budget, 2027, 2, (subs[0], 100), (subs[1], 100));
        var bill = await TestMoney.Bill(sql, me, budget, "2027-02-10", (subs[0], 30m));
        var body = new BillBody(new DateOnly(2027, 2, 10), "PriceSmart", "Compras", "USD", [new BillLineInput(subs[1], 45, "Frutas", null)]);
        var version = await TestMoney.Version<Bill>(sql, bill);
        var changed = await Run(sql, me, (db, access, balances) =>
            new ChangeBillService(db, access, balances, Today).Handle(new ChangeBillInput(bill, body, version), CancellationToken.None));

        var history = (await History(me, new(budget, Entity: "Bill", EntityId: bill))).Value.Items;

        Assert.True(changed.IsSuccess);
        Assert.Equal([AuditAction.Updated, AuditAction.Created], history.Select(i => i.Action));
        var correction = history[0].Changes;
        Assert.Equal(["La Colonia", "PriceSmart"], correction.GetProperty("merchant").EnumerateArray().Select(v => v.GetString()));
        Assert.Equal([[(subs[0], 30m)], [(subs[1], 45m)]], Lines(correction));
        Assert.Equal([[], [(subs[0], 30m)]], Lines(history[1].Changes));
    }

    [Fact]
    public async Task Filters_by_user_and_by_day_in_GMT_minus_6_and_keeps_other_budgets_out()
    {
        var zoe = await TestUsers.Create(sql, "Zoe");
        var budget = await TestBudgets.Create(sql, zoe, "Casa");
        var ana = await TestBudgets.Member(sql, budget, BudgetRole.Editor);
        await TestMoney.PoolEntry(sql, ana, budget, "2027-01-05", 100);
        await TestBudgets.Create(sql, zoe, "Otro");
        var today = Calendar.Today(TimeProvider.System);

        var byAna = (await History(zoe, new(budget, UserId: ana))).Value;
        var nobody = (await History(zoe, new(budget, UserId: int.MaxValue))).Value;
        var todays = (await History(zoe, new(budget, From: today, To: today))).Value;
        var yesterdays = (await History(zoe, new(budget, To: today.AddDays(-1)))).Value;
        var paged = (await History(zoe, new(budget, Page: 2, PageSize: 1))).Value;

        Assert.Equal([("PoolEntry", "Ana")], byAna.Items.Select(i => (i.Entity, i.User!.DisplayName)));
        Assert.Empty(nobody.Items);
        Assert.Equal(3, todays.TotalCount);
        Assert.Empty(yesterdays.Items);
        Assert.Equal((3, "Member"), (paged.TotalCount, Assert.Single(paged.Items).Entity));
    }

    [Fact]
    public async Task Rejects_bad_filters_together_and_hides_the_budget_from_outsiders()
    {
        var (me, budget) = await OwnBudget(sql);
        var gone = await TestBudgets.Member(sql, budget, BudgetRole.Viewer);
        await TestBudgets.RemoveMember(sql, budget, gone);

        var bad = await History(me, new(budget, Entity: "Pool", From: new DateOnly(2027, 2, 1), To: new DateOnly(2027, 1, 1), Page: 0));
        var orphan = await History(me, new(budget, EntityId: 3));

        Assert.Equal(
            ["Entity must be one of: Allocation, MonthBudget, PoolEntry, Bill, BillImage, Category, SubCategory, SinkingFundTarget, ScheduledBill, Member, Invitation, Budget, ExchangeRate", "From must be less than or equal to To", "Page must be greater than 0"],
            bad.Errors.Select(e => e.Message));
        Assert.Equal("Entity is required when entity id is given", Assert.Single(orphan.Errors).Message);
        Assert.IsType<NotFoundError>(Assert.Single((await History(gone, new(budget))).Errors));
        Assert.IsType<NotFoundError>(Assert.Single((await History(await TestUsers.Create(sql), new(budget))).Errors));
    }

    [Fact]
    public async Task A_deleted_account_shows_as_deleted_user_and_a_former_member_keeps_their_name()
    {
        var (me, budget) = await OwnBudget(sql);
        var former = await TestBudgets.Member(sql, budget, BudgetRole.Editor);
        var deleted = await TestBudgets.Member(sql, budget, BudgetRole.Editor);
        await As(former, db => Rename(db, budget, "Uno"));
        await As(deleted, db => Rename(db, budget, "Dos"));
        await TestBudgets.RemoveMember(sql, budget, former);
        await TestUsers.MarkDeleted(sql, deleted);

        var history = (await History(me, new(budget, Entity: "Budget"))).Value.Items;

        Assert.Equal([(deleted, "Deleted user"), (former, "Ana")], history.Take(2).Select(i => (i.User!.UserId, i.User.DisplayName)));
    }

    [Fact]
    public async Task An_exchange_rate_change_shows_in_every_budget_s_history()
    {
        var (me, budget) = await OwnBudget(sql);
        var (other, otherBudget) = await OwnBudget(sql);
        await TestRates.Clear(sql);
        try
        {
            await TestRates.Add(sql, "2005-01-01", 36.62m);

            var mine = (await History(me, new(budget, Entity: "exchangerate"))).Value.Items;
            var theirs = (await History(other, new(otherBudget, Entity: "ExchangeRate"))).Value.Items;

            Assert.Equal((AuditAction.Created, "2005-01-01"), (Assert.Single(mine).Action, mine[0].Changes.GetProperty("date").GetString()));
            Assert.Single(theirs);
        }
        finally
        {
            await TestRates.Clear(sql);
        }
    }

    private static async Task Rename(TakamuraDbContext db, int budgetId, string title) =>
        (await db.Budgets.SingleAsync(b => b.Id == budgetId)).Rename(title);

    private static List<List<(int, decimal)>> Lines(JsonElement changes) =>
        [.. changes.GetProperty("lines").EnumerateArray().Select(side => side.EnumerateArray()
            .Select(l => (l.GetProperty("subCategoryId").GetInt32(), l.GetProperty("originalAmount").GetDecimal())).ToList())];

    private async Task As(int userId, Func<TakamuraDbContext, Task> change)
    {
        await using var db = sql.CreateContext(TestUsers.SignedIn(userId));
        await change(db);
        await db.SaveChangesAsync();
    }

    private Task<Result<HistoryPage>> History(int userId, RetrieveHistoryInput input) =>
        Run(sql, userId, (db, access, _) => new RetrieveHistoryService(db, access).Handle(input, CancellationToken.None));
}
