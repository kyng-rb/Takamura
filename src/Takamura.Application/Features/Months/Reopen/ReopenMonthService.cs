using FluentResults;
using Takamura.Application.Features.Balances;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.Months.Reopen;

public sealed record ReopenMonthInput(int MonthBudgetId, string? IfMatch);

/// <summary>UC-043 A1: opens the plan again for any correction. Reopening an open month changes nothing.</summary>
public sealed class ReopenMonthService(TakamuraDbContext db, BudgetAccess access, BalanceCalculator balances)
{
    public async Task<Result<MonthPlan>> Handle(ReopenMonthInput input, CancellationToken cancellationToken)
    {
        var reopened = await access.WriteRow<MonthBudget>(input.MonthBudgetId, MonthPlans.Messages, input.IfMatch, Reopen, cancellationToken);
        return reopened.IsFailed ? reopened.ToResult() : await MonthPlans.Read(db, balances, reopened.Value, cancellationToken);
    }

    private static Task<Result> Reopen(MonthBudget monthBudget)
    {
        monthBudget.Reopen();
        return Task.FromResult(Result.Ok());
    }
}
