using FluentResults;
using Takamura.Application.Common;
using Takamura.Application.Features.Balances;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.PoolEntries.Create;

public sealed record CreatePoolEntryInput(int BudgetId, DateOnly? Date, string? Description, decimal? Amount);

/// <summary>UC-017: money into or out of the pool, in the month of its date. Money out can't make any month's pool negative (C14).</summary>
public sealed class CreatePoolEntryService(TakamuraDbContext db, BudgetAccess access, BalanceCalculator balances, TimeProvider time)
{
    public async Task<Result<PoolEntryOutput>> Handle(CreatePoolEntryInput input, CancellationToken cancellationToken)
    {
        var fields = PoolEntryFields.Validate(input.Date, input.Description, input.Amount, Calendar.Today(time));
        if (fields.IsFailed)
        {
            return fields.ToResult();
        }

        var allowed = await access.CanWrite(input.BudgetId, cancellationToken);
        return allowed.IsFailed ? allowed : await Record(input.BudgetId, fields.Value, cancellationToken);
    }

    private async Task<Result<PoolEntryOutput>> Record(int budgetId, (DateOnly Date, string Description, decimal Amount) entry, CancellationToken cancellationToken)
    {
        await using var transaction = await db.BeginBudgetWrite(budgetId, cancellationToken);
        var pool = (await balances.Pool(budgetId, cancellationToken)).WithEntry(YearMonth.Of(entry.Date), entry.Amount).EnsureNeverNegative();
        if (pool.IsFailed)
        {
            return pool;
        }

        var created = PoolEntry.Create(budgetId, entry.Date, entry.Description, entry.Amount);
        db.PoolEntries.Add(created);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return PoolEntryOutput.From(created);
    }
}
