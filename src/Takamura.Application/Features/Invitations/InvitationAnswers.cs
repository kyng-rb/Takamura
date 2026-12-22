using FluentResults;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.Invitations;

/// <summary>
/// What accepting and declining share (UC-004): the token's hash finds the invitation, whose budget is not the caller's yet, so
/// membership doesn't hide it while a deleted or archived budget does. Answers run as the budget's only writer, so two at once
/// see each other's result. Every token that can't be used is one that does not exist, so tokens can't be probed.
/// </summary>
internal static class InvitationAnswers
{
    public const string Missing = "Invitation does not exist";

    public static async Task<Result<T>> Answer<T>(TakamuraDbContext db, string? token, Func<BudgetInvitation, Task<Result<T>>> answer, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return Result.Fail("Token is required");
        }

        var hash = BudgetInvitation.Hash(token.Trim());
        var budgetId = await Usable(db).Where(i => i.TokenHash == hash).Select(i => (int?)i.BudgetId).SingleOrDefaultAsync(cancellationToken);
        if (budgetId is null)
        {
            return Result.Fail(new NotFoundError(Missing));
        }

        await using var transaction = await db.BeginBudgetWrite(budgetId.Value, cancellationToken);
        var invitation = await Usable(db).Include(i => i.Budget).SingleAsync(i => i.TokenHash == hash, cancellationToken);
        var answered = await answer(invitation);
        if (answered.IsSuccess)
        {
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        return answered;
    }

    private static IQueryable<BudgetInvitation> Usable(TakamuraDbContext db) =>
        db.BudgetInvitations.IgnoreQueryFilters([TakamuraDbContext.MembershipFilter]).Where(i => !i.Budget.IsArchived);
}
