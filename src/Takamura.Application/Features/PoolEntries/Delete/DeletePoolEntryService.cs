using FluentResults;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Features.Balances;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.PoolEntries.Delete;

public sealed record DeletePoolEntryInput(int PoolEntryId, string? IfMatch);

/// <summary>UC-018: removes a duplicate or a mistake (soft delete, C6), unless money already budgeted came from it (C14).</summary>
public sealed class DeletePoolEntryService(TakamuraDbContext db, BudgetAccess access, BalanceCalculator balances)
{
    public async Task<Result> Handle(DeletePoolEntryInput input, CancellationToken cancellationToken)
    {
        var budgetId = await access.CanWriteRow<PoolEntry>(input.PoolEntryId, PoolEntryFields.Missing, cancellationToken);
        if (budgetId.IsFailed)
        {
            return budgetId.ToResult();
        }

        await using var transaction = await db.BeginBudgetWrite(budgetId.Value, cancellationToken);
        var entry = await db.PoolEntries.SingleAsync(e => e.Id == input.PoolEntryId, cancellationToken);
        var allowed = RowVersions.Check(entry.RowVersion, input.IfMatch, PoolEntryFields.Changed);
        if (allowed.IsFailed)
        {
            return allowed;
        }

        var pool = (await balances.Pool(budgetId.Value, cancellationToken)).WithoutEntry(YearMonth.Of(entry.Date), entry.Amount).EnsureNeverNegative();
        if (pool.IsFailed)
        {
            return pool;
        }

        db.PoolEntries.Remove(entry);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Result.Ok();
    }
}
