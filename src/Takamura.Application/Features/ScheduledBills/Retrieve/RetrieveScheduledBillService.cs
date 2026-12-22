using FluentResults;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.ScheduledBills.Retrieve;

public sealed record RetrieveScheduledBillInput(int ScheduledBillId);

/// <summary>UC-030: one schedule with its version; 404 for anyone who is not a member of its budget (C1).</summary>
public sealed class RetrieveScheduledBillService(TakamuraDbContext db)
{
    public async Task<Result<ScheduledBillItem>> Handle(RetrieveScheduledBillInput input, CancellationToken cancellationToken)
    {
        var schedule = await db.ScheduledBills.AsNoTracking().Include(s => s.Lines).SingleOrDefaultAsync(s => s.Id == input.ScheduledBillId, cancellationToken);
        return schedule is null
            ? Result.Fail(new NotFoundError(ScheduledBillItems.Messages.Missing))
            : await ScheduledBillItems.Read(db, schedule, cancellationToken);
    }
}
