using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Features.Users;

namespace Takamura.Application.Tests;

/// <summary>Arranges users straight in the database, each with its own subject and email, so tests never share data.</summary>
public static class TestUsers
{
    public static Task<int> Create(SqlServerFixture sql, string displayName = "Ana") =>
        Create(sql, new CurrentUser(), displayName);

    public static Task<int> CreateAs(SqlServerFixture sql, int authorId) => Create(sql, SignedIn(authorId), "Ana");

    public static async Task MarkDeleted(SqlServerFixture sql, int userId)
    {
        await using var db = sql.CreateContext(new CurrentUser());
        await db.Users.Where(u => u.Id == userId)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.Status, EntityStatus.Deleted));
    }

    private static async Task<int> Create(SqlServerFixture sql, CurrentUser currentUser, string displayName)
    {
        await using var db = sql.CreateContext(currentUser);
        var user = User.Create(NewSubject(), NewEmail(), displayName);
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user.Id;
    }

    public static async Task<User> Read(SqlServerFixture sql, int userId)
    {
        await using var db = sql.CreateContext(new CurrentUser());
        return await db.Users.AsNoTracking().SingleAsync(u => u.Id == userId);
    }

    public static CurrentUser SignedIn(int userId)
    {
        var currentUser = new CurrentUser();
        currentUser.SignIn(userId);
        return currentUser;
    }

    public static string NewSubject() => Guid.NewGuid().ToString();

    public static string NewEmail() => $"{Guid.NewGuid():N}@example.com";
}
