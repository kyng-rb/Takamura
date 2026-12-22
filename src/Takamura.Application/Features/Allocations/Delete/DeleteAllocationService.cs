using FluentResults;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.Allocations.Delete;

public sealed record DeleteAllocationInput(int AllocationId, string? IfMatch);

/// <summary>UC-020: removes an allocation of an open month; in a closed one it is set to 0 with other changes that keep the total (UC-019).</summary>
public sealed class DeleteAllocationService(TakamuraDbContext db, BudgetAccess access)
{
    public async Task<Result> Handle(DeleteAllocationInput input, CancellationToken cancellationToken) =>
        (await access.WriteRow<Allocation>(input.AllocationId, AllocationMessages.Row, input.IfMatch, a => Delete(a, cancellationToken), cancellationToken)).ToResult();

    private async Task<Result> Delete(Allocation allocation, CancellationToken cancellationToken)
    {
        var monthBudget = await db.MonthBudgets.AsNoTracking()
            .SingleOrDefaultAsync(m => m.BudgetId == allocation.BudgetId && m.Year == allocation.Year && m.Month == allocation.Month, cancellationToken);
        var open = monthBudget?.EnsureOpen() ?? Result.Ok();
        if (open.IsSuccess)
        {
            db.Allocations.Remove(allocation);
        }

        return open;
    }
}
