using System.Linq.Expressions;
using FluentResults;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.Invitations.List;

public sealed record ListInvitationsInput(int BudgetId, string? State);

/// <summary>An invitation as the owner sees it; never its token.</summary>
public sealed record InvitationItem(int Id, string Email, BudgetRole Role, InvitationStatus State, DateTime ExpiresAt, DateTime CreatedAt);

/// <summary>UC-003: every invitation of a budget, newest first, with the state it is in now; optionally only one state.</summary>
public sealed class ListInvitationsService(TakamuraDbContext db, BudgetAccess access, TimeProvider time)
{
    public async Task<Result<IReadOnlyList<InvitationItem>>> Handle(ListInvitationsInput input, CancellationToken cancellationToken)
    {
        var state = input.State is null ? Result.Ok<InvitationStatus?>(null) : EnumNames.Parse<InvitationStatus>(input.State, "State").Map(s => (InvitationStatus?)s);
        var allowed = state.IsFailed ? state.ToResult() : await access.CanManage(input.BudgetId, cancellationToken);
        return allowed.IsFailed ? allowed : await Read(input.BudgetId, state.Value, cancellationToken);
    }

    private async Task<Result<IReadOnlyList<InvitationItem>>> Read(int budgetId, InvitationStatus? state, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow().UtcDateTime;
        var invitations = await db.BudgetInvitations.AsNoTracking()
            .Where(i => i.BudgetId == budgetId)
            .WhereIf(state is not null, In(state.GetValueOrDefault(), now))
            .OrderByDescending(i => i.Id)
            .ToListAsync(cancellationToken);
        return invitations.Select(i => new InvitationItem(i.Id, i.Email, i.Role, i.StatusAt(now), i.ExpiresAt, i.CreatedAt)).ToList();
    }

    private static Expression<Func<BudgetInvitation, bool>> In(InvitationStatus state, DateTime now) => state switch
    {
        InvitationStatus.Pending => i => i.State == InvitationState.Pending && i.ExpiresAt > now,
        InvitationStatus.Expired => i => i.State == InvitationState.Pending && i.ExpiresAt <= now,
        _ => i => i.State == Enum.Parse<InvitationState>(state.ToString()),
    };
}
