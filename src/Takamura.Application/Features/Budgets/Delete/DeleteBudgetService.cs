using FluentResults;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.Budgets.Delete;

public sealed record DeleteBudgetInput(int BudgetId, string? IfMatch);

/// <summary>UC-015: soft-deletes an archived budget (C6); every row under it becomes unreachable through C1 and members lose access.</summary>
public sealed class DeleteBudgetService(TakamuraDbContext db, BudgetAccess access)
{
    public async Task<Result> Handle(DeleteBudgetInput input, CancellationToken cancellationToken) =>
        (await access.ManageBudget(input.BudgetId, input.IfMatch, budget => budget.EnsureArchived().Bind(() =>
        {
            db.Remove(budget);
            return Result.Ok();
        }), cancellationToken)).ToResult();
}
