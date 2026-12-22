using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Features.Allocations;
using Takamura.Application.Features.Bills;
using Takamura.Application.Features.Months;
using Takamura.Application.Features.PoolEntries;

namespace Takamura.Application.Tests;

/// <summary>Arranges money rows straight in the database, so each test starts from the state it describes.</summary>
public static class TestMoney
{
    public static async Task<int> PoolEntry(SqlServerFixture sql, int userId, int budgetId, string date, decimal amount, string description = "Salario")
    {
        await using var db = sql.CreateContext(TestUsers.SignedIn(userId));
        var entry = Application.Features.PoolEntries.PoolEntry.Create(budgetId, Day(date), description, amount);
        db.PoolEntries.Add(entry);
        await db.SaveChangesAsync();
        return entry.Id;
    }

    public static async Task<int> MonthBudget(SqlServerFixture sql, int userId, int budgetId, int year, int month, decimal amount, bool closed = false)
    {
        await using var db = sql.CreateContext(TestUsers.SignedIn(userId));
        var monthBudget = Application.Features.Months.MonthBudget.Create(budgetId, new YearMonth(year, month), amount);
        if (closed)
        {
            monthBudget.Close(DateTime.UtcNow);
        }

        db.MonthBudgets.Add(monthBudget);
        await db.SaveChangesAsync();
        return monthBudget.Id;
    }

    /// <summary>A month budget that is exactly its allocations, funded by a pool entry of the same amount on its first day.</summary>
    public static async Task Month(SqlServerFixture sql, int userId, int budgetId, int year, int month, params (int SubCategoryId, decimal Amount)[] allocations)
    {
        var total = allocations.Sum(a => a.Amount);
        await PoolEntry(sql, userId, budgetId, $"{year:D4}-{month:D2}-01", total);
        await MonthBudget(sql, userId, budgetId, year, month, total);
        foreach (var (subCategoryId, amount) in allocations)
        {
            await Allocation(sql, userId, budgetId, subCategoryId, year, month, amount);
        }
    }

    public static async Task<int> Allocation(SqlServerFixture sql, int userId, int budgetId, int subCategoryId, int year, int month, decimal amount)
    {
        await using var db = sql.CreateContext(TestUsers.SignedIn(userId));
        var allocation = Application.Features.Allocations.Allocation.Create(budgetId, subCategoryId, new YearMonth(year, month), amount, null);
        db.Allocations.Add(allocation);
        await db.SaveChangesAsync();
        return allocation.Id;
    }

    public static async Task<int> Bill(
        SqlServerFixture sql, int userId, int budgetId, string date, params (int SubCategoryId, decimal Amount)[] lines) =>
        await Bill(sql, userId, budgetId, date, "La Colonia", Currency.USD, lines);

    public static async Task<int> Bill(
        SqlServerFixture sql, int userId, int budgetId, string date, string merchant, Currency currency, params (int SubCategoryId, decimal Amount)[] lines)
    {
        await using var db = sql.CreateContext(TestUsers.SignedIn(userId));
        var bill = Application.Features.Bills.Bill.Create(
            budgetId, Day(date), merchant, "Compras", currency, lines.Select(l => new NewBillLine(l.SubCategoryId, l.Amount, null, null)));
        db.Bills.Add(bill);
        await db.SaveChangesAsync();
        return bill.Id;
    }

    public static async Task Delete<T>(SqlServerFixture sql, int id)
        where T : EntityBase
    {
        await using var db = sql.CreateContext(new());
        await db.Set<T>().IgnoreQueryFilters().Where(e => e.Id == id).ExecuteUpdateAsync(s => s.SetProperty(e => e.Status, EntityStatus.Deleted));
    }

    /// <summary>The row's current version, as a client would have read it (C10).</summary>
    public static async Task<string> Version<T>(SqlServerFixture sql, int id)
        where T : EntityBase
    {
        await using var db = sql.CreateContext(new());
        return RowVersions.Format(await db.Set<T>().IgnoreQueryFilters().Where(e => e.Id == id).Select(e => e.RowVersion).SingleAsync());
    }

    public static async Task<string> MonthVersion(SqlServerFixture sql, int budgetId, int month)
    {
        await using var db = sql.CreateContext(new());
        return RowVersions.Format(await db.MonthBudgets.IgnoreQueryFilters()
            .Where(m => m.BudgetId == budgetId && m.Year == 2027 && m.Month == month).Select(m => m.RowVersion).SingleAsync());
    }

    public static DateOnly Day(string date) => DateOnly.Parse(date, CultureInfo.InvariantCulture);
}
