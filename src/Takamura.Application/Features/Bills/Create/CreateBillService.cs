using FluentResults;
using Takamura.Application.Common;
using Takamura.Application.Features.Balances;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.Bills.Create;

public sealed record CreateBillInput(int BudgetId, BillBody Body);

/// <summary>
/// UC-025: a receipt with its lines, each on its envelope, saved together (C9). Spending on an empty envelope is allowed:
/// the money was already spent, so the bill only warns (C11, README Rule 2).
/// </summary>
public sealed class CreateBillService(TakamuraDbContext db, BudgetAccess access, BalanceCalculator balances, TimeProvider time)
{
    public async Task<Result<RecordedBill>> Handle(CreateBillInput input, CancellationToken cancellationToken)
    {
        var draft = BillDrafts.Validate(input.Body, Calendar.Today(time));
        var allowed = draft.IsFailed ? draft.ToResult() : await access.CanWrite(input.BudgetId, cancellationToken);
        return allowed.IsFailed ? allowed : await Record(input.BudgetId, draft.Value, cancellationToken);
    }

    private async Task<Result<RecordedBill>> Record(int budgetId, BillDraft draft, CancellationToken cancellationToken)
    {
        var envelopes = await BillDrafts.Envelopes(db, budgetId, draft.Lines, new HashSet<int>(), cancellationToken);
        var rate = envelopes.IsFailed ? envelopes.ToResult() : await BillDrafts.Rate(db, draft, cancellationToken);
        if (rate.IsFailed)
        {
            return rate.ToResult();
        }

        var bill = Bill.Create(budgetId, draft.Date, draft.Merchant, draft.Description, draft.Currency, draft.Lines);
        db.Bills.Add(bill);
        await db.SaveChangesAsync(cancellationToken);
        return await BillDrafts.Read(db, balances, bill, envelopes.Value, rate.Value, Calendar.ThisMonth(time), cancellationToken);
    }
}
