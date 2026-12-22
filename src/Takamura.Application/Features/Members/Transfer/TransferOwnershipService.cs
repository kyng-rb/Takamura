using FluentResults;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Features.Users;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.Members.Transfer;

public sealed record TransferOwnershipInput(int BudgetId, int? UserId);

/// <summary>
/// UC-005: the owner hands the budget to another member, who becomes Owner while the old owner becomes Editor, in one transaction (C9).
/// Under the budget's write lock, the second of two transfers finds its caller no longer the owner (403).
/// </summary>
public sealed class TransferOwnershipService(TakamuraDbContext db, BudgetAccess access, ICurrentUser currentUser)
{
    public async Task<Result> Handle(TransferOwnershipInput input, CancellationToken cancellationToken)
    {
        var allowed = input.UserId is { } heir ? await Allowed(input.BudgetId, heir, cancellationToken) : Result.Fail("User id is required");
        return allowed.IsFailed ? allowed : await Transfer(input.BudgetId, input.UserId!.Value, cancellationToken);
    }

    private async Task<Result> Allowed(int budgetId, int heir, CancellationToken cancellationToken)
    {
        var managed = await access.CanManageActive(budgetId, cancellationToken);
        return managed.IsSuccess && heir == currentUser.Id ? Result.Fail("You already own this budget") : managed;
    }

    private async Task<Result> Transfer(int budgetId, int heir, CancellationToken cancellationToken)
    {
        await using var transaction = await db.BeginBudgetWrite(budgetId, cancellationToken);
        var members = await db.BudgetMembers.Where(m => m.BudgetId == budgetId && (m.UserId == currentUser.Id || m.UserId == heir)).ToListAsync(cancellationToken);
        var budget = await db.Budgets.SingleAsync(b => b.Id == budgetId, cancellationToken);
        var allowed = await Check(budget, members.SingleOrDefault(m => m.UserId == currentUser.Id), members.SingleOrDefault(m => m.UserId == heir), heir, cancellationToken);
        if (allowed.IsFailed)
        {
            return allowed;
        }

        // The old owner steps down first, so the one-owner index never sees two (catalog §7).
        members.Single(m => m.UserId == currentUser.Id).Become(BudgetRole.Editor);
        await db.SaveChangesAsync(cancellationToken);
        members.Single(m => m.UserId == heir).Become(BudgetRole.Owner);
        budget.TransferTo(heir);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Result.Ok();
    }

    private async Task<Result> Check(Budget budget, BudgetMember? owner, BudgetMember? heir, int heirId, CancellationToken cancellationToken)
    {
        if (owner?.Role != BudgetRole.Owner)
        {
            return Result.Fail(new ForbiddenError("Only the owner can do this"));
        }

        if (heir is null)
        {
            return Result.Fail(new NotFoundError(MemberRows.Messages.Missing));
        }

        var twin = await db.Budgets.IgnoreQueryFilters([TakamuraDbContext.MembershipFilter])
            .AnyAsync(b => b.OwnerUserId == heirId && b.Title == budget.Title && b.Id != budget.Id, cancellationToken);
        return twin ? Result.Fail($"The new owner already has a budget named {budget.Title}") : Result.Ok();
    }
}
