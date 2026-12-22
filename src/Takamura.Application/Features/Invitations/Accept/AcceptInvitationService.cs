using FluentResults;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Features.Users;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.Invitations.Accept;

public sealed record AcceptInvitationInput(string? Token);

public sealed record JoinedBudget(int BudgetId, string Title, BudgetRole Role);

/// <summary>
/// UC-004: whoever holds the token joins with the role offered, getting an account first if they have none (UC-001 A1).
/// The member and the accepted invitation are written together (C9). Accepting again answers the same (A2, A3).
/// </summary>
public sealed class AcceptInvitationService(TakamuraDbContext db, CurrentUser currentUser, TimeProvider time)
{
    public Task<Result<JoinedBudget>> Handle(AcceptInvitationInput input, CancellationToken cancellationToken) =>
        InvitationAnswers.Answer(db, input.Token, invitation => Join(invitation, cancellationToken), cancellationToken);

    private async Task<Result<JoinedBudget>> Join(BudgetInvitation invitation, CancellationToken cancellationToken)
    {
        var userId = currentUser.SignedInId ?? await Known(cancellationToken);
        var refused = await Refusal(invitation, userId, cancellationToken);
        if (refused is not null)
        {
            return refused;
        }

        if (invitation.State == InvitationState.Pending)
        {
            var joiner = userId ?? (await UserAccounts.Create(db, Newcomer, cancellationToken)).Id;
            currentUser.SignIn(joiner);
            db.BudgetMembers.Add(BudgetMember.Join(invitation.BudgetId, joiner, invitation.Role));
            invitation.Accept();
        }

        return new JoinedBudget(invitation.BudgetId, invitation.Budget.Title, invitation.Role);
    }

    private Newcomer Newcomer => currentUser.Newcomer ?? throw new InvalidOperationException("Neither a user nor a newcomer is calling");

    // A newcomer who already accepted (a retry after their account was made) has an account by now.
    private async Task<int?> Known(CancellationToken cancellationToken) =>
        await db.Users.Where(u => u.ExternalSubject == Newcomer.Subject).Select(u => (int?)u.Id).SingleOrDefaultAsync(cancellationToken);

    // Null when the caller may join, or already joined through this invitation (A2).
    private async Task<Result<JoinedBudget>?> Refusal(BudgetInvitation invitation, int? userId, CancellationToken cancellationToken)
    {
        if (invitation.WasAcceptedBy(userId))
        {
            return null;
        }

        if (!invitation.IsOpen(time.GetUtcNow().UtcDateTime))
        {
            return Result.Fail(new NotFoundError(InvitationAnswers.Missing));
        }

        return await IsMember(invitation.BudgetId, userId, cancellationToken) ? Result.Fail<JoinedBudget>("You are already a member of this budget") : null;
    }

    private async Task<bool> IsMember(int budgetId, int? userId, CancellationToken cancellationToken) =>
        userId is not null && await db.BudgetMembers.AnyAsync(m => m.BudgetId == budgetId && m.UserId == userId, cancellationToken);
}
