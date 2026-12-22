using Takamura.Application.Features.Balances;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Tests;

/// <summary>A budget of the caller's, and services built the way the API builds them, with today fixed at 2027-03-01 in GMT-6.</summary>
public static class TestServices
{
    public static readonly TestTime Today = TestTime.At("2027-03-01T12:00:00Z");

    public static async Task<(int Me, int Budget)> OwnBudget(SqlServerFixture sql)
    {
        var me = await TestUsers.Create(sql);
        return (me, await TestBudgets.Create(sql, me, "Casa"));
    }

    public static async Task<T> Run<T>(SqlServerFixture sql, int userId, Func<TakamuraDbContext, BudgetAccess, BalanceCalculator, Task<T>> handle)
    {
        var currentUser = TestUsers.SignedIn(userId);
        await using var db = sql.CreateContext(currentUser);
        return await handle(db, new BudgetAccess(db, currentUser), new BalanceCalculator(db));
    }
}
