using Microsoft.EntityFrameworkCore;
using Takamura.Application.Features.ExchangeRates;
using Takamura.Application.Features.Users;

namespace Takamura.Application.Tests;

/// <summary>
/// Exchange rates are universal (DEC-017): one test's rate would convert every other test's bills in córdobas, and its history
/// would show in every budget. A test that stores rates clears them before and after itself; the collection runs its tests one at a time.
/// </summary>
public static class TestRates
{
    public static async Task Clear(SqlServerFixture sql)
    {
        await using var db = sql.CreateContext(new CurrentUser());
        await db.ExchangeRates.IgnoreQueryFilters().ExecuteDeleteAsync();

        // Their history shows in every budget (UC-041): it goes too, so other tests read only their own.
        await db.AuditEntries.IgnoreQueryFilters().Where(a => a.BudgetId == null).ExecuteDeleteAsync();
    }

    public static async Task Add(SqlServerFixture sql, string date, decimal rate)
    {
        await using var db = sql.CreateContext(new CurrentUser());
        db.ExchangeRates.Add(ExchangeRate.Create(DateOnly.Parse(date, System.Globalization.CultureInfo.InvariantCulture), rate));
        await db.SaveChangesAsync();
    }
}
