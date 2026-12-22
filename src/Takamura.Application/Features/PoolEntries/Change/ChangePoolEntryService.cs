using FluentResults;
using Takamura.Application.Common;
using Takamura.Application.Features.Balances;
using Takamura.Application.Features.Budgets;

namespace Takamura.Application.Features.PoolEntries.Change;

/// <summary>A field left out (null) keeps its value.</summary>
public sealed record ChangePoolEntryInput(int PoolEntryId, DateOnly? Date, string? Description, decimal? Amount, string? IfMatch);

/// <summary>UC-018: corrects an entry. The pool must stay ≥ 0 from the earlier of the old and the new month on (C14).</summary>
public sealed class ChangePoolEntryService(BudgetAccess access, BalanceCalculator balances, TimeProvider time)
{
    public async Task<Result<PoolEntryOutput>> Handle(ChangePoolEntryInput input, CancellationToken cancellationToken)
    {
        var entry = await access.WriteRow<PoolEntry>(input.PoolEntryId, PoolEntryFields.Messages, input.IfMatch, e => Change(e, input, cancellationToken), cancellationToken);
        return entry.Map(PoolEntryOutput.From);
    }

    private async Task<Result> Change(PoolEntry entry, ChangePoolEntryInput input, CancellationToken cancellationToken)
    {
        var fields = Merged(entry, input);
        if (fields.IsFailed)
        {
            return fields.ToResult();
        }

        var (date, description, amount) = fields.Value;
        var pool = (await balances.Pool(entry.BudgetId, cancellationToken))
            .WithoutEntry(YearMonth.Of(entry.Date), entry.Amount).WithEntry(YearMonth.Of(date), amount).EnsureNeverNegative();
        if (pool.IsSuccess)
        {
            entry.Change(date, description, amount);
        }

        return pool;
    }

    // A field left out keeps its value; the result is checked as when recorded (UC-018).
    private Result<(DateOnly Date, string Description, decimal Amount)> Merged(PoolEntry entry, ChangePoolEntryInput input) =>
        PoolEntryFields.Validate(input.Date ?? entry.Date, input.Description ?? entry.Description, input.Amount ?? entry.Amount, Calendar.Today(time));
}
