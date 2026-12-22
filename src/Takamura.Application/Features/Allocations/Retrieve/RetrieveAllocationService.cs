using FluentResults;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.Allocations.Retrieve;

public sealed record RetrieveAllocationInput(int AllocationId);

public sealed record AllocationDetail(
    int Id, int Year, int Month, int SubCategoryId, decimal Amount, string? Description, AllocationType Type, string Currency, string RowVersion) : IVersioned;

/// <summary>UC-020: one allocation with its version, for any member of its budget.</summary>
public sealed class RetrieveAllocationService(TakamuraDbContext db)
{
    public async Task<Result<AllocationDetail>> Handle(RetrieveAllocationInput input, CancellationToken cancellationToken)
    {
        var allocation = await db.Allocations.AsNoTracking()
            .Where(a => a.Id == input.AllocationId)
            .Select(a => new { a.Id, a.Year, a.Month, a.SubCategoryId, a.Amount, a.Description, a.SubCategory.Type, a.RowVersion })
            .SingleOrDefaultAsync(cancellationToken);
        return allocation is null
            ? Result.Fail(new NotFoundError(AllocationMessages.Row.Missing))
            : new AllocationDetail(
                allocation.Id, allocation.Year, allocation.Month, allocation.SubCategoryId, allocation.Amount, allocation.Description,
                Allocation.TypeOf(allocation.Type), "USD", RowVersions.Format(allocation.RowVersion));
    }
}
