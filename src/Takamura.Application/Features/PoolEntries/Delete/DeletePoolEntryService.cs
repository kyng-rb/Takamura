using FluentResults;
using Takamura.Application.Common;
using Takamura.Application.Features.Balances;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.PoolEntries.Delete;

public sealed record DeletePoolEntryInput(int PoolEntryId, string? IfMatch);

/// <summary>UC-018: removes a duplicate or a mistake (soft delete, C6), unless money already budgeted came from it (C14).</summary>
public sealed class DeletePoolEntryService(TakamuraDbContext db, BudgetAccess access, BalanceCalculator balances)
{
    public async Task<Result> Handle(DeletePoolEntryInput input, CancellationToken cancellationToken) =>
        (await access.WriteRow<PoolEntry>(input.PoolEntryId, PoolEntryFields.Messages, input.IfMatch, e => Delete(e, cancellationToken), cancellationToken)).ToResult();

    private async Task<Result> Delete(PoolEntry entry, CancellationToken cancellationToken)
    {
        var pool = (await balances.Pool(entry.BudgetId, cancellationToken)).WithoutEntry(YearMonth.Of(entry.Date), entry.Amount).EnsureNeverNegative();
        if (pool.IsSuccess)
        {
            db.PoolEntries.Remove(entry);
        }

        return pool;
    }
}
