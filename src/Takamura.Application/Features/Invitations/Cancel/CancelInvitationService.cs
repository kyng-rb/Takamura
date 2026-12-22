using FluentResults;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.Invitations.Cancel;

public sealed record CancelInvitationInput(int InvitationId);

/// <summary>UC-003 A1: the owner withdraws an invitation. No If-Match: an invitation is never edited, and cancelling twice ends the same.</summary>
public sealed class CancelInvitationService(TakamuraDbContext db, BudgetAccess access)
{
    public async Task<Result> Handle(CancelInvitationInput input, CancellationToken cancellationToken)
    {
        var budgetId = await db.BudgetInvitations.Where(i => i.Id == input.InvitationId).Select(i => (int?)i.BudgetId).SingleOrDefaultAsync(cancellationToken);
        var allowed = budgetId is null
            ? Result.Fail(new NotFoundError("Invitation does not exist"))
            : await access.CanManageActive(budgetId.Value, cancellationToken);
        if (allowed.IsFailed)
        {
            return allowed;
        }

        var invitation = await db.BudgetInvitations.SingleAsync(i => i.Id == input.InvitationId, cancellationToken);
        var cancelled = invitation.Cancel();
        if (cancelled.IsSuccess)
        {
            await db.SaveChangesAsync(cancellationToken);
        }

        return cancelled;
    }
}
