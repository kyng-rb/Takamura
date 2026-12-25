using FluentResults;
using Takamura.Application.Common;
using Takamura.Application.Features.Bills;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Features.Users;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.ScheduledBills.Create;

public sealed record CreateScheduledBillInput(int BudgetId, ScheduledBillBody Body);

/// <summary>UC-030 define: a schedule authored by the caller, due first on its day on or after its start date or today (C5).</summary>
public sealed class CreateScheduledBillService(TakamuraDbContext db, BudgetAccess access, ICurrentUser currentUser, TimeProvider time)
{
    public async Task<Result<ScheduledBillItem>> Handle(CreateScheduledBillInput input, CancellationToken cancellationToken)
    {
        var draft = ScheduledBillItems.Validate(input.Body).Bind(d => ScheduledBillItems.NotPast(d.Repeats, Calendar.Today(time)).ToResult(d));
        var allowed = draft.IsFailed ? draft.ToResult() : await access.CanWrite(input.BudgetId, cancellationToken);
        return allowed.IsFailed ? allowed : await Create(input.BudgetId, draft.Value, cancellationToken);
    }

    private async Task<Result<ScheduledBillItem>> Create(int budgetId, ScheduleDraft draft, CancellationToken cancellationToken)
    {
        var envelopes = await BillDrafts.Envelopes(db, budgetId, draft.Bill.Lines, new HashSet<int>(), cancellationToken);
        if (envelopes.IsFailed)
        {
            return envelopes.ToResult();
        }

        var schedule = db.ScheduledBills.Add(ScheduledBill.Create(budgetId, currentUser.Id, draft, Calendar.Today(time))).Entity;
        await db.SaveChangesAsync(cancellationToken);
        return await ScheduledBillItems.Read(db, schedule, cancellationToken);
    }
}
