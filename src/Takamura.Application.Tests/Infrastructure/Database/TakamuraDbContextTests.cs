using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Features.Users;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Tests.Infrastructure.Database;

// Conventions every entity gets from the DbContext (catalog §7, EntityBase): authorship (C7), soft delete (C6, NFR-DATA-07),
// rowversion (C10), UTC timestamps (NFR-DATA-09), Spanish text (NFR-DATA-06).
[Collection(SqlServerTests.Name)]
public sealed class TakamuraDbContextTests(SqlServerFixture sql)
{
    [Fact]
    public async Task A_new_row_records_when_and_by_whom_it_was_created()
    {
        var author = await TestUsers.Create(sql);
        var before = DateTime.UtcNow;

        var id = await TestUsers.CreateAs(sql, author);

        var user = await TestUsers.Read(sql, id);
        Assert.Equal(EntityStatus.Created, user.Status);
        Assert.Equal((author, author), (user.CreatedByUserId, user.LastUpdatedByUserId));
        Assert.Equal(DateTimeKind.Utc, user.CreatedAt.Kind);
        Assert.InRange(user.CreatedAt, before.AddSeconds(-1), DateTime.UtcNow.AddSeconds(1));
        Assert.Equal(user.CreatedAt, user.LastUpdateAt);
        Assert.NotEqual(0UL, user.RowVersion);
    }

    [Fact]
    public async Task A_row_created_with_nobody_signed_in_has_no_author()
    {
        var id = await TestUsers.Create(sql);

        var user = await TestUsers.Read(sql, id);
        Assert.Equal((null, null), (user.CreatedByUserId, user.LastUpdatedByUserId));
    }

    [Fact]
    public async Task A_changed_row_records_when_and_by_whom_it_was_changed_and_gets_a_new_rowversion()
    {
        var id = await TestUsers.Create(sql);
        var editor = await TestUsers.Create(sql);
        var original = await TestUsers.Read(sql, id);

        await using (var db = sql.CreateContext(TestUsers.SignedIn(editor)))
        {
            var user = await db.Users.SingleAsync(u => u.Id == id);
            user.ChangeEmail(TestUsers.NewEmail());
            await db.SaveChangesAsync();
        }

        var changed = await TestUsers.Read(sql, id);
        Assert.Equal(EntityStatus.Updated, changed.Status);
        Assert.Equal((null, editor), (changed.CreatedByUserId, changed.LastUpdatedByUserId));
        Assert.Equal(original.CreatedAt, changed.CreatedAt);
        Assert.True(changed.LastUpdateAt > original.LastUpdateAt);
        Assert.NotEqual(original.RowVersion, changed.RowVersion);
    }

    [Fact]
    public async Task A_deleted_row_is_absent_from_every_read()
    {
        var id = await TestUsers.Create(sql);
        await TestUsers.MarkDeleted(sql, id);

        await using var db = sql.CreateContext(new CurrentUser());
        Assert.False(await db.Users.AnyAsync(u => u.Id == id));
    }

    // Data that belongs to nobody's budget. BudgetMember is the membership itself: it is read through its filtered Budget (NFR-SEC-03).
    private static readonly Type[] Global = [typeof(User), typeof(BudgetMember), typeof(Takamura.Application.Features.ExchangeRates.ExchangeRate)];

    [Fact]
    public async Task Removing_an_entity_keeps_its_row_marked_deleted_by_whom_removed_it()
    {
        var me = await TestUsers.Create(sql);
        var budget = await TestBudgets.Create(sql, me, "Casa");
        await using (var db = sql.CreateContext(TestUsers.SignedIn(me)))
        {
            db.Budgets.Remove(await db.Budgets.SingleAsync(b => b.Id == budget));
            await db.SaveChangesAsync();
        }

        await using var check = sql.CreateContext(new());
        var row = await check.Budgets.IgnoreQueryFilters().SingleAsync(b => b.Id == budget);
        Assert.Equal((EntityStatus.Deleted, (int?)me), (row.Status, row.LastUpdatedByUserId));
    }

    [Fact]
    public void Every_entity_but_the_global_ones_shows_only_the_callers_budgets()
    {
        using var db = sql.CreateContext(new CurrentUser());

        var scoped = db.Model.GetEntityTypes().Where(t => !Global.Contains(t.ClrType)).ToList();

        Assert.Contains(scoped, t => t.ClrType == typeof(Budget));
        Assert.All(scoped, t => Assert.True(
            t.GetDeclaredQueryFilters().Any(f => f.Key == TakamuraDbContext.MembershipFilter), $"{t.ClrType.Name} has no Membership filter"));
    }

    [Fact]
    public async Task Spanish_text_round_trips_exactly()
    {
        var id = await TestUsers.Create(sql, displayName: "Compañía Educación ✓");

        Assert.Equal("Compañía Educación ✓", (await TestUsers.Read(sql, id)).DisplayName);
    }

    [Fact]
    public async Task Two_users_cannot_share_a_subject()
    {
        var subject = TestUsers.NewSubject();
        await using var db = sql.CreateContext(new CurrentUser());
        db.Users.Add(User.Create(subject, TestUsers.NewEmail(), "Ana"));
        db.Users.Add(User.Create(subject, TestUsers.NewEmail(), "Luis"));

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }
}
