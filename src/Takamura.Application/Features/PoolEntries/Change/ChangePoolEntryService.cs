using FluentResults;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Features.Balances;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.PoolEntries.Change;

/// <summary>A field left out (null) keeps its value.</summary>
public sealed record ChangePoolEntryInput(int PoolEntryId, DateOnly? Date, string? Description, decimal? Amount, string? IfMatch);

/// <summary>UC-018: corrects an entry. The pool must stay ≥ 0 from the earlier of the old and the new month on (C14).</summary>
public sealed class ChangePoolEntryService(TakamuraDbContext db, BudgetAccess access, BalanceCalculator balances, TimeProvider time)
{
    public async Task<Result<PoolEntryOutput>> Handle(ChangePoolEntryInput input, CancellationToken cancellationToken)
    {
        var budgetId = await access.CanWriteRow<PoolEntry>(input.PoolEntryId, PoolEntryFields.Missing, cancellationToken);
        if (budgetId.IsFailed)
        {
            return budgetId.ToResult();
        }

        await using var transaction = await db.BeginBudgetWrite(budgetId.Value, cancellationToken);
        var entry = await db.PoolEntries.SingleAsync(e => e.Id == input.PoolEntryId, cancellationToken);
        var changed = RowVersions.Check(entry.RowVersion, input.IfMatch, PoolEntryFields.Changed)
            .Bind(() => PoolEntryFields.Validate(input.Date ?? entry.Date, input.Description ?? entry.Description, input.Amount ?? entry.Amount, Calendar.Today(time)));
        if (changed.IsFailed)
        {
            return changed.ToResult();
        }

        var (date, description, amount) = changed.Value;
        var pool = (await balances.Pool(budgetId.Value, cancellationToken))
            .WithoutEntry(YearMonth.Of(entry.Date), entry.Amount).WithEntry(YearMonth.Of(date), amount).EnsureNeverNegative();
        if (pool.IsFailed)
        {
            return pool;
        }

        entry.Change(date, description, amount);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return PoolEntryOutput.From(entry);
    }
}
