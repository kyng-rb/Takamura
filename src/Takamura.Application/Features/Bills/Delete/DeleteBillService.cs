using FluentResults;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.Bills.Delete;

public sealed record DeleteBillInput(int BillId, string? IfMatch);

/// <summary>UC-026: removes a duplicate or a fully refunded bill; its lines go with it (C6, DEC-021).</summary>
public sealed class DeleteBillService(TakamuraDbContext db, BudgetAccess access)
{
    public async Task<Result> Handle(DeleteBillInput input, CancellationToken cancellationToken) =>
        (await access.WriteRow<Bill>(input.BillId, BillMessages.Row, input.IfMatch, bill =>
        {
            db.Remove(bill);
            return Task.FromResult(Result.Ok());
        }, cancellationToken)).ToResult();
}
