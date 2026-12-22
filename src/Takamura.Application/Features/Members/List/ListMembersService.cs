using FluentResults;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.Members.List;

public sealed record ListMembersInput(int BudgetId);

/// <summary>UC-005: who has access to a budget, for any member.</summary>
public sealed class ListMembersService(TakamuraDbContext db, BudgetAccess access)
{
    public async Task<Result<IReadOnlyList<MemberItem>>> Handle(ListMembersInput input, CancellationToken cancellationToken)
    {
        var allowed = await access.CanRead(input.BudgetId, cancellationToken);
        return allowed.IsFailed ? allowed : await MemberRows.Read(db, db.BudgetMembers.Where(m => m.BudgetId == input.BudgetId), cancellationToken);
    }
}
