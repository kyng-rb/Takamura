using FluentResults;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.Members;

/// <summary>A member as UC-005 shows them: who they are and their role since they joined.</summary>
public sealed record MemberItem(int MemberId, int UserId, string DisplayName, string Email, BudgetRole Role, DateTime JoinedAt, string RowVersion) : IVersioned;

/// <summary>What the member actions share: their messages, how members are read, and how one member is changed.</summary>
internal static class MemberRows
{
    public static readonly RowMessages Messages = new("Member does not exist", "Member was changed by someone else");

    /// <summary>
    /// Owner first, then by display name (UC-005). A former account keeps its row and name. Ignoring a filter ignores it for the
    /// whole query, so the members' own soft delete is written out here.
    /// </summary>
    public static async Task<List<MemberItem>> Read(TakamuraDbContext db, IQueryable<BudgetMember> members, CancellationToken cancellationToken)
    {
        var rows = await members.Where(m => m.Status != EntityStatus.Deleted)
            .Join(db.Users.IgnoreQueryFilters([TakamuraDbContext.SoftDeleteFilter]), m => m.UserId, u => u.Id, (m, u) => new { Member = m, u.DisplayName, u.Email })
            .OrderBy(r => r.Member.Role == BudgetRole.Owner ? 0 : 1).ThenBy(r => r.DisplayName).ThenBy(r => r.Member.Id)
            .Select(r => new { r.Member.Id, r.Member.UserId, r.DisplayName, r.Email, r.Member.Role, r.Member.CreatedAt, r.Member.RowVersion })
            .ToListAsync(cancellationToken);
        return [.. rows.Select(r => new MemberItem(r.Id, r.UserId, r.DisplayName, r.Email, r.Role, r.CreatedAt, RowVersions.Format(r.RowVersion)))];
    }

    /// <summary>
    /// One member, addressed by id, of a budget the caller sees (C1), as the budget's only writer: <paramref name="allow"/> decides who
    /// may do it, then the version read (C10), then <paramref name="apply"/>.
    /// </summary>
    public static async Task<Result<BudgetMember>> Write(
        TakamuraDbContext db, int memberId, string? ifMatch, Func<BudgetMember, Task<Result>> allow, Action<BudgetMember> apply, CancellationToken cancellationToken)
    {
        var budgetId = await db.BudgetMembers.Where(m => m.Id == memberId && db.Budgets.Any(b => b.Id == m.BudgetId))
            .Select(m => (int?)m.BudgetId).SingleOrDefaultAsync(cancellationToken);
        if (budgetId is null)
        {
            return Result.Fail(new NotFoundError(Messages.Missing));
        }

        await using var transaction = await db.BeginBudgetWrite(budgetId.Value, cancellationToken);
        var member = await db.BudgetMembers.SingleAsync(m => m.Id == memberId, cancellationToken);
        var allowed = await allow(member);
        allowed = allowed.IsSuccess ? RowVersions.Check(member.RowVersion, ifMatch, Messages.Changed) : allowed;
        if (allowed.IsFailed)
        {
            return allowed;
        }

        apply(member);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return member;
    }
}
