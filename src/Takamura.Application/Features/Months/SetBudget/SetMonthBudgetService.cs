using FluentResults;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Features.Balances;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.Months.SetBudget;

public sealed record SetMonthBudgetInput(int BudgetId, int? Year, int? Month, decimal? Amount, string? IfMatch);

/// <summary>
/// UC-042: creates or replaces what a month takes from the pool. Never below what is assigned, never more than the pool
/// and later months leave (C14), never in a closed month (C15). The same amount twice changes nothing.
/// </summary>
public sealed class SetMonthBudgetService(TakamuraDbContext db, BudgetAccess access, BalanceCalculator balances)
{
    public async Task<Result<MonthPlan>> Handle(SetMonthBudgetInput input, CancellationToken cancellationToken)
    {
        var month = YearMonth.Create(input.Year ?? 0, input.Month ?? 0);
        var amount = Money.Amount(input.Amount, a => a > 0, "must be greater than 0");
        var valid = Result.Merge(month.ToResult(), amount.ToResult());
        if (valid.IsFailed)
        {
            return valid;
        }

        var allowed = await access.CanWrite(input.BudgetId, cancellationToken);
        return allowed.IsFailed ? allowed : await Set(input.BudgetId, month.Value, amount.Value, input.IfMatch, cancellationToken);
    }

    private async Task<Result<MonthPlan>> Set(int budgetId, YearMonth month, decimal amount, string? ifMatch, CancellationToken cancellationToken)
    {
        await using var transaction = await db.BeginBudgetWrite(budgetId, cancellationToken);
        var existing = await db.MonthBudgets.SingleOrDefaultAsync(m => m.BudgetId == budgetId && m.Year == month.Year && m.Month == month.Month, cancellationToken);
        var pool = await balances.Pool(budgetId, cancellationToken);
        var allocated = await MonthPlans.Allocated(db, budgetId, month, cancellationToken);
        var allowed = Check(existing, ifMatch, amount, allocated, pool, month);
        if (allowed.IsFailed)
        {
            return allowed;
        }

        var monthBudget = existing ?? db.MonthBudgets.Add(MonthBudget.Create(budgetId, month, amount)).Entity;
        monthBudget.ChangeAmount(amount);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return MonthPlans.For(monthBudget, allocated, pool.WithMonthBudget(month, amount)) with { Created = existing is null };
    }

    // Replacing names the version it read (C10) and only an open month (C15).
    private static Result Replaceable(MonthBudget? existing, string? ifMatch) =>
        existing is null ? Result.Ok() : RowVersions.Check(existing.RowVersion, ifMatch, MonthPlans.Messages.Changed).Bind(existing.EnsureOpen);

    private static Result Check(MonthBudget? existing, string? ifMatch, decimal amount, decimal allocated, PoolLedger pool, YearMonth month)
    {
        var current = Replaceable(existing, ifMatch);
        if (current.IsFailed)
        {
            return current;
        }

        if (amount < allocated)
        {
            return Result.Fail($"Month budget can't be less than what is already assigned ({Money.Format(allocated)})");
        }

        var after = pool.WithMonthBudget(month, amount).EnsureNeverNegative();
        var most = (existing?.Amount ?? 0) + pool.CanRaiseBy(month);
        return after.IsFailed ? Result.Fail($"{after.Errors[0].Message}; this month can take at most {Money.Format(most)}") : after;
    }
}
