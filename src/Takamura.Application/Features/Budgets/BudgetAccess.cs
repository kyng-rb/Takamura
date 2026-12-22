using FluentResults;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Features.Users;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.Budgets;

/// <summary>
/// C1 and the permission matrix of catalog §2, in one place for every feature (NFR-MAINT-01, NFR-SEC-04).
/// A budget the caller isn't a member of doesn't exist for them (404); C12: an archived budget is read-only.
/// </summary>
public sealed class BudgetAccess(TakamuraDbContext db, ICurrentUser currentUser)
{
    public async Task<Result> CanRead(int budgetId, CancellationToken cancellationToken) =>
        (await Find(budgetId, cancellationToken)).ToResult();

    /// <summary>A filtered read: every input error first (C8), then membership (C1), then <paramref name="read"/>.</summary>
    public async Task<Result<T>> Read<T>(int budgetId, IReadOnlyCollection<string> inputErrors, Func<Task<Result<T>>> read, CancellationToken cancellationToken)
    {
        if (inputErrors.Count > 0)
        {
            return Result.Fail(inputErrors);
        }

        var allowed = await CanRead(budgetId, cancellationToken);
        return allowed.IsFailed ? allowed : await read();
    }

    /// <summary>A read of one month asked for from outside (<c>?year&amp;month</c>): the month's errors first, then membership, then <paramref name="read"/>.</summary>
    public Task<Result<T>> Read<T>(int budgetId, Result<YearMonth> month, Func<YearMonth, Task<T>> read, CancellationToken cancellationToken) =>
        Read(budgetId, [.. month.Errors.Select(e => e.Message)], async () => Result.Ok(await read(month.ValueOrDefault)), cancellationToken);

    /// <summary>Money rows and categories: Owner and Editor, in a budget that isn't archived.</summary>
    public async Task<Result> CanWrite(int budgetId, CancellationToken cancellationToken)
    {
        var membership = await Find(budgetId, cancellationToken);
        if (membership.IsFailed)
        {
            return membership.ToResult();
        }

        if (membership.Value.Role == BudgetRole.Viewer)
        {
            return Result.Fail(new ForbiddenError("Only editors and owners can change this budget"));
        }

        return membership.Value.IsArchived ? Result.Fail("Budget is archived") : Result.Ok();
    }

    /// <summary>Renaming, archiving, deleting, sharing and transferring the budget: the Owner only.</summary>
    public async Task<Result> CanManage(int budgetId, CancellationToken cancellationToken) =>
        (await Owned(budgetId, cancellationToken)).ToResult();

    /// <summary>Inviting, changing a role and transferring: the Owner only, in a budget that isn't archived (C12).</summary>
    public async Task<Result> CanManageActive(int budgetId, CancellationToken cancellationToken)
    {
        var owned = await Owned(budgetId, cancellationToken);
        return owned.IsFailed ? owned.ToResult() : owned.Value.IsArchived ? Result.Fail("Budget is archived") : Result.Ok();
    }

    /// <summary>
    /// A row addressed by its own id (C1): 404 with <paramref name="missing"/> when the caller can't see it,
    /// then <see cref="CanWrite"/> on its budget. Answers the budget, for the write that follows.
    /// </summary>
    public Task<Result<int>> CanWriteRow<T>(int id, string missing, CancellationToken cancellationToken)
        where T : class, IBudgetRow =>
        CanWriteRow(db.Set<T>().Where(r => r.Id == id).Select(r => (int?)r.BudgetId), missing, cancellationToken);

    /// <summary>The same for a row that reaches its budget through another row: <paramref name="budgetOfRow"/> answers its budget, or nothing.</summary>
    public async Task<Result<int>> CanWriteRow(IQueryable<int?> budgetOfRow, string missing, CancellationToken cancellationToken)
    {
        var budgetId = await budgetOfRow.SingleOrDefaultAsync(cancellationToken);
        if (budgetId is null)
        {
            return Result.Fail(new NotFoundError(missing));
        }

        var allowed = await CanWrite(budgetId.Value, cancellationToken);
        return allowed.IsFailed ? allowed : budgetId.Value;
    }

    /// <summary>
    /// The one way to change or delete a row addressed by its id: <see cref="CanWriteRow{T}"/>, then, as the budget's only writer,
    /// the row's version (C10) and <paramref name="change"/>. Saves only when every check passed.
    /// </summary>
    public Task<Result<T>> WriteRow<T>(int id, RowMessages messages, string? ifMatch, Func<T, Task<Result>> change, CancellationToken cancellationToken)
        where T : EntityBase, IBudgetRow =>
        WriteRow(id, db.Set<T>().Where(r => r.Id == id).Select(r => (int?)r.BudgetId), messages, ifMatch, change, cancellationToken);

    /// <summary>The same for a row that reaches its budget through another row (a subcategory through its category).</summary>
    public async Task<Result<T>> WriteRow<T>(
        int id, IQueryable<int?> budgetOfRow, RowMessages messages, string? ifMatch, Func<T, Task<Result>> change, CancellationToken cancellationToken)
        where T : EntityBase
    {
        var budgetId = await CanWriteRow(budgetOfRow, messages.Missing, cancellationToken);
        if (budgetId.IsFailed)
        {
            return budgetId.ToResult();
        }

        await using var transaction = await db.BeginBudgetWrite(budgetId.Value, cancellationToken);
        var row = await db.Set<T>().SingleAsync(r => r.Id == id, cancellationToken);
        var changed = RowVersions.Check(row.RowVersion, ifMatch, messages.Changed);
        changed = changed.IsSuccess ? await change(row) : changed;
        if (changed.IsFailed)
        {
            return changed;
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return row;
    }

    /// <summary>
    /// UC-015: the budget itself, by its owner, with the version read (C10). An archived budget may still be renamed,
    /// unarchived or deleted (C12), so this does not check archiving.
    /// </summary>
    public async Task<Result<Budget>> ManageBudget(int budgetId, string? ifMatch, Func<Budget, Result> change, CancellationToken cancellationToken)
    {
        var allowed = await CanManage(budgetId, cancellationToken);
        if (allowed.IsFailed)
        {
            return allowed;
        }

        await using var transaction = await db.BeginBudgetWrite(budgetId, cancellationToken);
        var budget = await db.Budgets.SingleAsync(b => b.Id == budgetId, cancellationToken);
        var changed = RowVersions.Check(budget.RowVersion, ifMatch, "Budget was changed by someone else").Bind(() => change(budget));
        if (changed.IsFailed)
        {
            return changed;
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return budget;
    }

    private async Task<Result<Membership>> Find(int budgetId, CancellationToken cancellationToken)
    {
        var membership = await db.Budgets.AsNoTracking()
            .Where(b => b.Id == budgetId)
            .Select(b => new Membership(b.Members.Where(m => m.UserId == currentUser.Id).Select(m => m.Role).First(), b.IsArchived))
            .SingleOrDefaultAsync(cancellationToken);
        return membership is null ? Result.Fail(new NotFoundError("Budget does not exist")) : membership;
    }

    private async Task<Result<Membership>> Owned(int budgetId, CancellationToken cancellationToken)
    {
        var membership = await Find(budgetId, cancellationToken);
        return membership.IsFailed || membership.Value.Role == BudgetRole.Owner
            ? membership
            : Result.Fail(new ForbiddenError("Only the owner can do this"));
    }

    private sealed record Membership(BudgetRole Role, bool IsArchived);
}
