using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Takamura.Application.Infrastructure.Database;

public static class BudgetWrites
{
    /// <summary>
    /// One writer of a budget's money at a time: the checks that read the pool and the month (C14, C15, UC-019) and the save
    /// run inside this transaction, so two requests can't both pass a check that only one of them may pass.
    /// </summary>
    public static async Task<IDbContextTransaction> BeginBudgetWrite(this TakamuraDbContext db, int budgetId, CancellationToken cancellationToken)
    {
        var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var resource = $"budget-{budgetId}";
        await db.Database.ExecuteSqlAsync(
            $"EXEC sp_getapplock @Resource = {resource}, @LockMode = 'Exclusive', @LockOwner = 'Transaction'", cancellationToken);
        return transaction;
    }
}
