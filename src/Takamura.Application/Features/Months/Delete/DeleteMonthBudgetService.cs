using FluentResults;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.Months.Delete;

public sealed record DeleteMonthBudgetInput(int MonthBudgetId, string? IfMatch);

/// <summary>UC-042 A2: an open month with no allocations gives its whole budget back to the pool.</summary>
public sealed class DeleteMonthBudgetService(TakamuraDbContext db, BudgetAccess access)
{
    public async Task<Result> Handle(DeleteMonthBudgetInput input, CancellationToken cancellationToken) =>
        (await access.WriteRow<MonthBudget>(input.MonthBudgetId, MonthPlans.Messages, input.IfMatch, m => Delete(m, cancellationToken), cancellationToken)).ToResult();

    private async Task<Result> Delete(MonthBudget monthBudget, CancellationToken cancellationToken)
    {
        var open = monthBudget.EnsureOpen();
        if (open.IsFailed)
        {
            return open;
        }

        var month = monthBudget.Period;
        if (await db.Allocations.AnyAsync(a => a.BudgetId == monthBudget.BudgetId && a.Year == month.Year && a.Month == month.Month, cancellationToken))
        {
            return Result.Fail("Remove the month's allocations before deleting its budget");
        }

        db.MonthBudgets.Remove(monthBudget);
        return Result.Ok();
    }
}
