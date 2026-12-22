using FluentResults;
using Takamura.Application.Features.Users;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.Budgets.List;

public sealed record ListBudgetsInput(bool IncludeArchived);

/// <summary>UC-014: the budgets the caller is a member of (the membership filter, C1). Archived ones only when asked for.</summary>
public sealed class ListBudgetsService(TakamuraDbContext db, ICurrentUser currentUser)
{
    public async Task<Result<IReadOnlyList<BudgetSummary>>> Handle(ListBudgetsInput input, CancellationToken cancellationToken) =>
        await BudgetSummaries.Read(db.Budgets.Where(b => input.IncludeArchived || !b.IsArchived), currentUser.Id, cancellationToken);
}
