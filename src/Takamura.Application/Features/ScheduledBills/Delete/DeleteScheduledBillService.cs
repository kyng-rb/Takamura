using FluentResults;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.ScheduledBills.Delete;

public sealed record DeleteScheduledBillInput(int ScheduledBillId, string? IfMatch);

/// <summary>UC-030: soft-deletes the schedule (C6); the bills it already recorded stay.</summary>
public sealed class DeleteScheduledBillService(TakamuraDbContext db, BudgetAccess access)
{
    public async Task<Result> Handle(DeleteScheduledBillInput input, CancellationToken cancellationToken) =>
        (await access.WriteRow<ScheduledBill>(input.ScheduledBillId, ScheduledBillItems.Messages, input.IfMatch, schedule =>
        {
            db.Remove(schedule);
            return Task.FromResult(Result.Ok());
        }, cancellationToken)).ToResult();
}
