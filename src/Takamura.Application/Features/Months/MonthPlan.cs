using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Features.Balances;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.Months;

/// <summary>A month as the screens see it: NotSet until it has a month budget (UC-022).</summary>
public enum MonthStatus
{
    NotSet,
    Open,
    Closed,
}

/// <summary>A month budget after a write (UC-042, UC-043), in dollars (C3).</summary>
public sealed record MonthPlan(
    string Currency,
    int MonthBudgetId,
    int Year,
    int Month,
    decimal Amount,
    MonthStatus State,
    DateTime? ClosedAt,
    decimal Allocated,
    decimal LeftToAssign,
    decimal CanRaiseBy,
    decimal PoolBalance,
    string RowVersion) : IVersioned
{
    /// <summary>True when the write created the month budget: 201 instead of 200.</summary>
    [JsonIgnore]
    public bool Created { get; init; }
}

/// <summary>What the month actions share: their messages and how a month's figures are read (catalog §4.3).</summary>
internal static class MonthPlans
{
    public static readonly RowMessages Messages = new("Month budget does not exist", "Month budget was changed by someone else");

    /// <summary>Allocated(m): the month's allocations.</summary>
    public static Task<decimal> Allocated(TakamuraDbContext db, int budgetId, YearMonth month, CancellationToken cancellationToken) =>
        db.Allocations.Where(a => a.BudgetId == budgetId && a.Year == month.Year && a.Month == month.Month).SumAsync(a => a.Amount, cancellationToken);

    public static MonthStatus StatusOf(MonthBudget monthBudget) =>
        monthBudget.State == MonthBudgetState.Closed ? MonthStatus.Closed : MonthStatus.Open;

    public static MonthPlan For(MonthBudget monthBudget, decimal allocated, PoolLedger pool) => new(
        "USD",
        monthBudget.Id,
        monthBudget.Year,
        monthBudget.Month,
        monthBudget.Amount,
        StatusOf(monthBudget),
        monthBudget.ClosedAt,
        allocated,
        monthBudget.Amount - allocated,
        pool.CanRaiseBy(monthBudget.Period),
        pool.Statement(monthBudget.Period).Balance,
        RowVersions.Format(monthBudget.RowVersion));

    public static async Task<MonthPlan> Read(TakamuraDbContext db, BalanceCalculator balances, MonthBudget monthBudget, CancellationToken cancellationToken) =>
        For(monthBudget, await Allocated(db, monthBudget.BudgetId, monthBudget.Period, cancellationToken), await balances.Pool(monthBudget.BudgetId, cancellationToken));
}
