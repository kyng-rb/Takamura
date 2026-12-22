using FluentResults;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Features.Users;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.Members.Remove;

public sealed record RemoveMemberInput(int MemberId, string? IfMatch);

/// <summary>
/// UC-005: the owner removes someone else, or a member leaves, also from an archived budget so nobody is stuck in it (C12).
/// The member row is soft-deleted (C6): their rows keep their authorship and they can be invited again.
/// </summary>
public sealed class RemoveMemberService(TakamuraDbContext db, BudgetAccess access, ICurrentUser currentUser)
{
    public async Task<Result> Handle(RemoveMemberInput input, CancellationToken cancellationToken)
    {
        async Task<Result> Allow(BudgetMember member) => member.UserId != currentUser.Id
            ? await access.CanManage(member.BudgetId, cancellationToken)
            : member.Role == BudgetRole.Owner ? Result.Fail("The owner cannot leave the budget; transfer ownership first") : Result.Ok();

        return (await MemberRows.Write(db, input.MemberId, input.IfMatch, Allow, m => db.Remove(m), cancellationToken)).ToResult();
    }
}
