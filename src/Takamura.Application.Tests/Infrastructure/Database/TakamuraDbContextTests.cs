using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Features.Users;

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

        var user = await Read(id);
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

        var user = await Read(id);
        Assert.Equal((null, null), (user.CreatedByUserId, user.LastUpdatedByUserId));
    }

    [Fact]
    public async Task A_changed_row_records_when_and_by_whom_it_was_changed_and_gets_a_new_rowversion()
    {
        var id = await TestUsers.Create(sql);
        var editor = await TestUsers.Create(sql);
        var original = await Read(id);

        await using (var db = sql.CreateContext(TestUsers.SignedIn(editor)))
        {
            var user = await db.Users.SingleAsync(u => u.Id == id);
            user.ChangeEmail(TestUsers.NewEmail());
            await db.SaveChangesAsync();
        }

        var changed = await Read(id);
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

    [Fact]
    public async Task Spanish_text_round_trips_exactly()
    {
        var id = await TestUsers.Create(sql, displayName: "Compañía Educación ✓");

        Assert.Equal("Compañía Educación ✓", (await Read(id)).DisplayName);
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

    private async Task<User> Read(int id)
    {
        await using var db = sql.CreateContext(new CurrentUser());
        return await db.Users.AsNoTracking().SingleAsync(u => u.Id == id);
    }
}
