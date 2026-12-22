using FluentResults;
using Takamura.Application.Common;
using Takamura.Application.Features.Balances;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.Months.Close;

public sealed record CloseMonthInput(int MonthBudgetId, string? IfMatch);

/// <summary>UC-043: closes a month whose budget is assigned exactly (DEC-013). Closing a closed month changes nothing.</summary>
public sealed class CloseMonthService(TakamuraDbContext db, BudgetAccess access, BalanceCalculator balances, TimeProvider time)
{
    public async Task<Result<MonthPlan>> Handle(CloseMonthInput input, CancellationToken cancellationToken)
    {
        var closed = await access.WriteRow<MonthBudget>(input.MonthBudgetId, MonthPlans.Messages, input.IfMatch, m => Close(m, cancellationToken), cancellationToken);
        return closed.IsFailed ? closed.ToResult() : await MonthPlans.Read(db, balances, closed.Value, cancellationToken);
    }

    private async Task<Result> Close(MonthBudget monthBudget, CancellationToken cancellationToken)
    {
        var unassigned = monthBudget.Amount - await MonthPlans.Allocated(db, monthBudget.BudgetId, monthBudget.Period, cancellationToken);
        if (unassigned != 0)
        {
            return Result.Fail($"{monthBudget.Period} can't be closed: {Money.Format(unassigned)} of its budget is still unassigned");
        }

        monthBudget.Close(time.GetUtcNow().UtcDateTime);
        return Result.Ok();
    }
}
