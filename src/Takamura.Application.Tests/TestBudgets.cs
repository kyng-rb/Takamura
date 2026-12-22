using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Features.Budgets;

namespace Takamura.Application.Tests;

/// <summary>Arranges budgets and memberships straight in the database, for states no action builds yet (sharing, archiving).</summary>
public static class TestBudgets
{
    public static async Task<int> Create(SqlServerFixture sql, int ownerId, string title)
    {
        await using var db = sql.CreateContext(TestUsers.SignedIn(ownerId));
        var budget = Budget.Create(title, ownerId);
        db.Budgets.Add(budget);
        await db.SaveChangesAsync();
        return budget.Id;
    }

    /// <summary>A new user who joins the budget with the role.</summary>
    public static async Task<int> Member(SqlServerFixture sql, int budgetId, BudgetRole role)
    {
        var userId = await TestUsers.Create(sql);
        await AddMember(sql, budgetId, userId, role);
        return userId;
    }

    public static async Task AddMember(SqlServerFixture sql, int budgetId, int userId, BudgetRole role)
    {
        await using var db = sql.CreateContext(new());
        var now = DateTime.UtcNow;
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO BudgetMembers (BudgetId, UserId, Role, Status, CreatedAt, LastUpdateAt)
            VALUES ({budgetId}, {userId}, {role.ToString()}, {nameof(EntityStatus.Created)}, {now}, {now})
            """);
    }

    public static async Task RemoveMember(SqlServerFixture sql, int budgetId, int userId)
    {
        await using var db = sql.CreateContext(new());
        await db.BudgetMembers.Where(m => m.BudgetId == budgetId && m.UserId == userId)
            .ExecuteUpdateAsync(s => s.SetProperty(m => m.Status, EntityStatus.Deleted));
    }

    public static async Task Archive(SqlServerFixture sql, int budgetId)
    {
        await using var db = sql.CreateContext(new());
        await db.Budgets.IgnoreQueryFilters().Where(b => b.Id == budgetId)
            .ExecuteUpdateAsync(s => s.SetProperty(b => b.IsArchived, true));
    }

    public static async Task Delete(SqlServerFixture sql, int budgetId)
    {
        await using var db = sql.CreateContext(new());
        await db.Budgets.IgnoreQueryFilters().Where(b => b.Id == budgetId)
            .ExecuteUpdateAsync(s => s.SetProperty(b => b.Status, EntityStatus.Deleted));
    }
}
