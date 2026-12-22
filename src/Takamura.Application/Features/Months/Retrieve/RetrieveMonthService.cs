using FluentResults;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Features.Balances;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.Months.Retrieve;

/// <summary>Both or neither: neither means this month in GMT-6 (C5).</summary>
public sealed record RetrieveMonthInput(int BudgetId, int? Year, int? Month);

public sealed record MonthPool(decimal CarriedIn, decimal In, decimal Out, decimal MonthBudget, decimal Balance);

public sealed record MonthPart(
    int Year,
    int Month,
    int? MonthBudgetId,
    decimal MonthBudget,
    decimal Allocated,
    decimal LeftToAssign,
    MonthStatus State,
    DateTime? ClosedAt,
    decimal CanRaiseBy,
    string? RowVersion);

public sealed record MonthOverview(string Currency, MonthPool Pool, MonthPart Month);

/// <summary>UC-022: the pool and the month budget, computed on every read from catalog §4.3, for any member.</summary>
public sealed class RetrieveMonthService(TakamuraDbContext db, BudgetAccess access, BalanceCalculator balances, TimeProvider time)
{
    public async Task<Result<MonthOverview>> Handle(RetrieveMonthInput input, CancellationToken cancellationToken)
    {
        var month = Month(input);
        if (month.IsFailed)
        {
            return month.ToResult();
        }

        var allowed = await access.CanRead(input.BudgetId, cancellationToken);
        return allowed.IsFailed ? allowed : await Read(input.BudgetId, month.Value, cancellationToken);
    }

    private Result<YearMonth> Month(RetrieveMonthInput input) => (input.Year, input.Month) switch
    {
        (null, null) => Calendar.ThisMonth(time),
        ({ } year, { } month) => YearMonth.Create(year, month),
        _ => Result.Fail("Year and month go together"),
    };

    private async Task<MonthOverview> Read(int budgetId, YearMonth month, CancellationToken cancellationToken)
    {
        var pool = await balances.Pool(budgetId, cancellationToken);
        var monthBudget = await db.MonthBudgets.AsNoTracking()
            .SingleOrDefaultAsync(m => m.BudgetId == budgetId && m.Year == month.Year && m.Month == month.Month, cancellationToken);
        var allocated = await MonthPlans.Allocated(db, budgetId, month, cancellationToken);
        var statement = pool.Statement(month);
        return new MonthOverview(
            "USD",
            new MonthPool(statement.CarriedIn, statement.In, statement.Out, statement.MonthBudget, statement.Balance),
            new MonthPart(
                month.Year,
                month.Month,
                monthBudget?.Id,
                statement.MonthBudget,
                allocated,
                statement.MonthBudget - allocated,
                monthBudget is null ? MonthStatus.NotSet : MonthPlans.StatusOf(monthBudget),
                monthBudget?.ClosedAt,
                pool.CanRaiseBy(month),
                monthBudget is null ? null : RowVersions.Format(monthBudget.RowVersion)));
    }
}
