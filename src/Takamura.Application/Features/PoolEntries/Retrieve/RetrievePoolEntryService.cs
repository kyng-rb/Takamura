using FluentResults;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.PoolEntries.Retrieve;

public sealed record RetrievePoolEntryInput(int PoolEntryId);

/// <summary>UC-017: one entry, for any member of its budget.</summary>
public sealed class RetrievePoolEntryService(TakamuraDbContext db)
{
    public async Task<Result<PoolEntryOutput>> Handle(RetrievePoolEntryInput input, CancellationToken cancellationToken)
    {
        var entry = await db.PoolEntries.AsNoTracking().SingleOrDefaultAsync(e => e.Id == input.PoolEntryId, cancellationToken);
        return entry is null ? Result.Fail(new NotFoundError(PoolEntryFields.Missing)) : PoolEntryOutput.From(entry);
    }
}
