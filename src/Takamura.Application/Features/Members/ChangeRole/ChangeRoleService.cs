using FluentResults;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.Members.ChangeRole;

public sealed record ChangeRoleInput(int MemberId, string? Role, string? IfMatch);

/// <summary>UC-005: the owner moves another member between Editor and Viewer; the owner's own role changes only by transfer.</summary>
public sealed class ChangeRoleService(TakamuraDbContext db, BudgetAccess access)
{
    public async Task<Result<MemberItem>> Handle(ChangeRoleInput input, CancellationToken cancellationToken)
    {
        var role = MemberRoles.Parse(input.Role);
        if (role.IsFailed)
        {
            return role.ToResult();
        }

        async Task<Result> Allow(BudgetMember member)
        {
            var allowed = await access.CanManageActive(member.BudgetId, cancellationToken);
            return allowed.IsSuccess && member.Role == BudgetRole.Owner ? Result.Fail("The owner's role changes only by transferring ownership") : allowed;
        }

        var changed = await MemberRows.Write(db, input.MemberId, input.IfMatch, Allow, m => m.Become(role.Value), cancellationToken);
        return changed.IsFailed
            ? changed.ToResult()
            : (await MemberRows.Read(db, db.BudgetMembers.Where(m => m.Id == input.MemberId), cancellationToken)).Single();
    }
}
