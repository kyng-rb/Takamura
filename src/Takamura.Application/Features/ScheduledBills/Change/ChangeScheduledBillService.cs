using FluentResults;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Features.Bills;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.ScheduledBills.Change;

public sealed record ChangeScheduledBillInput(int ScheduledBillId, ScheduledBillBody Body, string? IfMatch);

/// <summary>
/// UC-030 change: any field of the definition, the rest kept, checked as when defined. The next date is counted again from the
/// start date or today and the error is cleared: this is how a paused schedule resumes.
/// </summary>
public sealed class ChangeScheduledBillService(TakamuraDbContext db, BudgetAccess access, TimeProvider time)
{
    public async Task<Result<ScheduledBillItem>> Handle(ChangeScheduledBillInput input, CancellationToken cancellationToken)
    {
        var schedule = await access.WriteRow<ScheduledBill>(input.ScheduledBillId, ScheduledBillItems.Messages, input.IfMatch, s => Change(s, input.Body, cancellationToken), cancellationToken);
        return schedule.IsFailed ? schedule.ToResult() : await ScheduledBillItems.Read(db, schedule.Value, cancellationToken);
    }

    private async Task<Result> Change(ScheduledBill schedule, ScheduledBillBody body, CancellationToken cancellationToken)
    {
        await db.Entry(schedule).Collection(s => s.Lines).LoadAsync(cancellationToken);
        var draft = ScheduledBillItems.Validate(Merged(schedule, body))
            .Bind(d => (schedule.IsOnceOn(d.Repeats.StartDate) ? Result.Ok() : ScheduledBillItems.NotPast(d.Repeats, Calendar.Today(time))).ToResult(d));
        if (draft.IsFailed)
        {
            return draft.ToResult();
        }

        // Lines it already has may stay on an envelope archived since, as a bill's correction may (UC-026); the run pauses on them.
        var alreadyOn = schedule.Lines.Select(l => l.SubCategoryId).ToHashSet();
        var envelopes = await BillDrafts.Envelopes(db, schedule.BudgetId, draft.Value.Bill.Lines, alreadyOn, cancellationToken);
        if (envelopes.IsSuccess)
        {
            db.RemoveRange(schedule.Lines);
            schedule.Replace(draft.Value, Calendar.Today(time));
        }

        return envelopes.ToResult();
    }

    // A field left out keeps its value: the bill's fields here, when it repeats below.
    private static ScheduledBillBody Merged(ScheduledBill s, ScheduledBillBody body) => Repeating(s, body) with
    {
        Merchant = body.Merchant ?? s.Merchant,
        Description = body.Description ?? s.Description,
        Currency = body.Currency ?? s.Currency.ToString(),
        Lines = body.Lines ?? [.. s.Lines.OrderBy(l => l.Position).Select(l => new BillLineInput(l.SubCategoryId, l.OriginalAmount, l.Description, l.Quantity))],
    };

    private static ScheduledBillBody Repeating(ScheduledBill s, ScheduledBillBody body) =>
        new(null, null, null, null, body.Frequency ?? s.Frequency.ToString(), body.DayOfMonth ?? s.DayOfMonth, body.StartDate ?? s.StartDate, body.EndDate ?? s.EndDate);
}
