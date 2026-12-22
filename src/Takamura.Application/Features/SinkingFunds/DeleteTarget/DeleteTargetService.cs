using FluentResults;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.SinkingFunds.DeleteTarget;

public sealed record DeleteTargetInput(int SubCategoryId, string? IfMatch);

/// <summary>UC-034: soft-deletes the active cycle (C6), also of an archived fund (a correction, C12). The money stays in the envelope.</summary>
public sealed class DeleteTargetService(TakamuraDbContext db, BudgetAccess access)
{
    public async Task<Result> Handle(DeleteTargetInput input, CancellationToken cancellationToken) =>
        (await FundTargets.WriteActive(db, access, input.SubCategoryId, input.IfMatch, Remove, cancellationToken)).ToResult();

    private Task<Result> Remove(SinkingFundTarget target)
    {
        db.Remove(target);
        return Task.FromResult(Result.Ok());
    }
}
