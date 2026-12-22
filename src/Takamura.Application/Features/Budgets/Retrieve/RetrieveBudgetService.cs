using FluentResults;
using Takamura.Application.Common;
using Takamura.Application.Features.Users;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.Budgets.Retrieve;

public sealed record RetrieveBudgetInput(int Id);

/// <summary>UC-014: one budget by id, archived or not (C12). A budget the caller isn't a member of doesn't exist for them (C1).</summary>
public sealed class RetrieveBudgetService(TakamuraDbContext db, ICurrentUser currentUser)
{
    public async Task<Result<BudgetSummary>> Handle(RetrieveBudgetInput input, CancellationToken cancellationToken)
    {
        var budgets = await BudgetSummaries.Read(db.Budgets.Where(b => b.Id == input.Id), currentUser.Id, cancellationToken);
        return budgets.Count == 0 ? Result.Fail(new NotFoundError("Budget does not exist")) : budgets[0];
    }
}
