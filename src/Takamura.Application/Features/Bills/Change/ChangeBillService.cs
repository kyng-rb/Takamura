using FluentResults;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Features.Balances;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.Bills.Change;

public sealed record ChangeBillInput(
    int BillId, DateOnly? Date, string? Merchant, string? Description, string? Currency, IReadOnlyList<BillLineInput>? Lines, string? IfMatch);

/// <summary>
/// UC-026: replaces a bill's header and every line at once (C9), checked as when it was recorded (UC-025).
/// A store refund is recorded here by lowering or removing the refunded lines (DEC-021).
/// </summary>
public sealed class ChangeBillService(TakamuraDbContext db, BudgetAccess access, BalanceCalculator balances, TimeProvider time)
{
    public async Task<Result<RecordedBill>> Handle(ChangeBillInput input, CancellationToken cancellationToken)
    {
        var draft = BillDrafts.Validate(input.Date, input.Merchant, input.Description, input.Currency, input.Lines, Calendar.Today(time));
        if (draft.IsFailed)
        {
            return draft.ToResult();
        }

        Dictionary<int, string> envelopes = [];
        decimal rate = 0;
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
        return bill.IsFailed ? bill.ToResult() : await BillDrafts.Read(balances, bill.Value, envelopes, rate, cancellationToken);
    }

    private async Task<Result<(Dictionary<int, string> Envelopes, decimal Rate)>> Check(Bill bill, BillDraft draft, CancellationToken cancellationToken)
    {
        await db.Entry(bill).Collection(b => b.Lines).LoadAsync(cancellationToken);
        var alreadyOn = bill.Lines.Select(l => l.SubCategoryId).ToHashSet();
        var envelopes = await BillDrafts.Envelopes(db, bill.BudgetId, draft, alreadyOn, cancellationToken);
        var rate = envelopes.IsFailed ? envelopes.ToResult() : await BillDrafts.Rate(draft, cancellationToken);
        return rate.IsFailed ? rate.ToResult() : (envelopes.Value, rate.Value);
    }
}
