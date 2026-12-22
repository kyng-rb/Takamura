using FluentResults;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.ScheduledBills.List;

public sealed record ListScheduledBillsInput(int BudgetId);

/// <summary>UC-030: a budget's schedules, the next due first; for any member.</summary>
public sealed class ListScheduledBillsService(TakamuraDbContext db, BudgetAccess access)
{
    public Task<Result<IReadOnlyList<ScheduledBillItem>>> Handle(ListScheduledBillsInput input, CancellationToken cancellationToken) =>
        access.Read<IReadOnlyList<ScheduledBillItem>>(input.BudgetId, [], async () =>
        {
            var schedules = await db.ScheduledBills.AsNoTracking().Include(s => s.Lines)
                .Where(s => s.BudgetId == input.BudgetId).OrderBy(s => s.NextDate).ThenBy(s => s.Merchant).ThenBy(s => s.Id)
                .ToListAsync(cancellationToken);
            return await ScheduledBillItems.Read(db, schedules, cancellationToken);
        }, cancellationToken);
}
