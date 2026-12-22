using System.Net.Mail;
using FluentResults;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.Invitations.Create;

public sealed record CreateInvitationInput(int BudgetId, string? Email, string? Role);

/// <summary>The token is in this answer only: the owner hands it to the person (UC-003 step 4).</summary>
public sealed record CreatedInvitation(int Id, string Token, DateTime ExpiresAt, IReadOnlyList<string> Warnings);

/// <summary>
/// UC-003: the owner offers Editor or Viewer to an email that is not a member's and has no pending invitation here.
/// Emails are trimmed and compared ignoring case. Takamura sends no email.
/// </summary>
public sealed class CreateInvitationService(TakamuraDbContext db, BudgetAccess access, TimeProvider time)
{
    public async Task<Result<CreatedInvitation>> Handle(CreateInvitationInput input, CancellationToken cancellationToken)
    {
        var email = Text.Required(input.Email, "Email").Bind(ValidEmail);
        var role = MemberRoles.Parse(input.Role);
        var valid = Result.Merge(email.ToResult(), role.ToResult());
        var allowed = valid.IsFailed ? valid : await access.CanManageActive(input.BudgetId, cancellationToken);
        return allowed.IsFailed ? allowed : await Invite(input.BudgetId, email.Value, role.Value, cancellationToken);
    }

    private static Result<string> ValidEmail(string email) =>
        MailAddress.TryCreate(email, out var address) && address.Address == email ? email : Result.Fail("Email must be a valid email address");

    private async Task<Result<CreatedInvitation>> Invite(int budgetId, string email, BudgetRole role, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow().UtcDateTime;
        await using var transaction = await db.BeginBudgetWrite(budgetId, cancellationToken);
        if (await db.BudgetMembers.AnyAsync(m => m.BudgetId == budgetId && db.Users.Any(u => u.Id == m.UserId && u.Email == email), cancellationToken))
        {
            return Result.Fail("A member with this email already exists");
        }

        if (await db.BudgetInvitations.AnyAsync(i => i.BudgetId == budgetId && i.Email == email && i.State == InvitationState.Pending && i.ExpiresAt > now, cancellationToken))
        {
            return Result.Fail("An invitation for this email is already pending");
        }

        var (invitation, token) = BudgetInvitation.Create(budgetId, email, role, now);
        db.BudgetInvitations.Add(invitation);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new CreatedInvitation(invitation.Id, token, invitation.ExpiresAt, []);
    }
}
