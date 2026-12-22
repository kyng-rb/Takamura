using FluentResults;
using Takamura.Application.Common;
using Takamura.Application.Features.Balances;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.Bills.Create;

public sealed record CreateBillInput(int BudgetId, DateOnly? Date, string? Merchant, string? Description, string? Currency, IReadOnlyList<BillLineInput>? Lines);

/// <summary>
/// UC-025: a receipt with its lines, each on its envelope, saved together (C9). Spending on an empty envelope is allowed:
/// the money was already spent, so the bill only warns (C11, README Rule 2).
/// </summary>
public sealed class CreateBillService(TakamuraDbContext db, BudgetAccess access, BalanceCalculator balances, TimeProvider time)
{
    public async Task<Result<RecordedBill>> Handle(CreateBillInput input, CancellationToken cancellationToken)
    {
        var draft = BillDrafts.Validate(input.Date, input.Merchant, input.Description, input.Currency, input.Lines, Calendar.Today(time));
        if (draft.IsFailed)
        {
            return draft.ToResult();
        }

        var allowed = await access.CanWrite(input.BudgetId, cancellationToken);
        return allowed.IsFailed ? allowed : await Record(input.BudgetId, draft.Value, cancellationToken);
    }

    private async Task<Result<RecordedBill>> Record(int budgetId, BillDraft draft, CancellationToken cancellationToken)
    {
        var envelopes = await BillDrafts.Envelopes(db, budgetId, draft, new HashSet<int>(), cancellationToken);
        var rate = envelopes.IsFailed ? envelopes.ToResult() : await BillDrafts.Rate(draft, cancellationToken);
        if (rate.IsFailed)
        {
            return rate.ToResult();
        }

        var bill = Bill.Create(budgetId, draft.Date, draft.Merchant, draft.Description, draft.Currency, draft.Lines);
        db.Bills.Add(bill);
        await db.SaveChangesAsync(cancellationToken);
        return await BillDrafts.Read(balances, bill, envelopes.Value, rate.Value, cancellationToken);
    }
}
