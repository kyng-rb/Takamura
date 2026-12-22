using FluentResults;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Features.Balances;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Features.ExchangeRates;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.Bills.Change;

public sealed record ChangeBillInput(int BillId, BillBody Body, string? IfMatch);

/// <summary>
/// UC-026: replaces a bill's header and every line at once (C9), checked as when it was recorded (UC-025).
/// A store refund is recorded here by lowering or removing the refunded lines (DEC-021). A bill a schedule recorded is an ordinary bill (UC-030).
/// </summary>
public sealed class ChangeBillService(TakamuraDbContext db, BudgetAccess access, BalanceCalculator balances, TimeProvider time)
{
    public async Task<Result<RecordedBill>> Handle(ChangeBillInput input, CancellationToken cancellationToken)
    {
        var draft = BillDrafts.Validate(input.Body, Calendar.Today(time));
        if (draft.IsFailed)
        {
            return draft.ToResult();
        }

        Dictionary<int, string> envelopes = [];
        RateOn rate = null!;
        var bill = await access.WriteRow<Bill>(input.BillId, BillMessages.Row, input.IfMatch, async bill =>
        {
            var checkedDraft = await Check(bill, draft.Value, cancellationToken);
            if (checkedDraft.IsSuccess)
            {
                (envelopes, rate) = checkedDraft.Value;
                db.BillLines.RemoveRange(bill.Lines);
                bill.Replace(draft.Value.Date, draft.Value.Merchant, draft.Value.Description, draft.Value.Currency, draft.Value.Lines);
            }

            return checkedDraft.ToResult();
        }, cancellationToken);
        return bill.IsFailed ? bill.ToResult() : await BillDrafts.Read(db, balances, bill.Value, envelopes, rate, Calendar.ThisMonth(time), cancellationToken);
    }

    private async Task<Result<(Dictionary<int, string> Envelopes, RateOn Rate)>> Check(Bill bill, BillDraft draft, CancellationToken cancellationToken)
    {
        await db.Entry(bill).Collection(b => b.Lines).LoadAsync(cancellationToken);
        var alreadyOn = bill.Lines.Select(l => l.SubCategoryId).ToHashSet();
        var envelopes = await BillDrafts.Envelopes(db, bill.BudgetId, draft.Lines, alreadyOn, cancellationToken);
        var day = envelopes.IsFailed ? envelopes.ToResult() : await FreeDay(bill, draft.Date, cancellationToken);
        var rate = day.IsFailed ? day.ToResult<RateOn>() : await BillDrafts.Rate(db, draft, cancellationToken);
        return rate.IsFailed ? rate.ToResult() : (envelopes.Value, rate.Value);
    }

    // UC-030: a schedule records one bill per day, deleted ones included, so a bill it recorded can't move onto another of its days.
    private async Task<Result> FreeDay(Bill bill, DateOnly date, CancellationToken cancellationToken)
    {
        var taken = bill.ScheduledBillId is { } scheduleId && date != bill.Date
            && await db.Bills.IgnoreQueryFilters().AnyAsync(b => b.ScheduledBillId == scheduleId && b.Date == date, cancellationToken);
        return taken ? Result.Fail($"The schedule that recorded this bill already has one on {date:yyyy-MM-dd}") : Result.Ok();
    }
}
