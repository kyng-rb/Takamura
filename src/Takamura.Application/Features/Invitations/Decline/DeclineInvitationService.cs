using FluentResults;
using Takamura.Application.Common;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.Invitations.Decline;

public sealed record DeclineInvitationInput(string? Token);

/// <summary>UC-004 A1: whoever holds the token refuses it. A newcomer who declines gets no account.</summary>
public sealed class DeclineInvitationService(TakamuraDbContext db, TimeProvider time)
{
    public async Task<Result> Handle(DeclineInvitationInput input, CancellationToken cancellationToken) =>
        (await InvitationAnswers.Answer(db, input.Token, Decline, cancellationToken)).ToResult();

    private Task<Result<bool>> Decline(BudgetInvitation invitation)
    {
        if (!invitation.IsOpen(time.GetUtcNow().UtcDateTime))
        {
            return Task.FromResult(Result.Fail<bool>(new NotFoundError(InvitationAnswers.Missing)));
        }

        invitation.Decline();
        return Task.FromResult(Result.Ok(true));
    }
}
