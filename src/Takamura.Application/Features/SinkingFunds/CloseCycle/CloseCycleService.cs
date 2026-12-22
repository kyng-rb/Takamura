using FluentResults;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Features.Balances;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.SinkingFunds.CloseCycle;

public sealed record CloseCycleInput(int SubCategoryId, int? PaidYear, int? PaidMonth, string? IfMatch);

/// <summary>Both cycles in the UC-034 shape; <see cref="Next"/> is null for a one-off goal.</summary>
public sealed record ClosedCycle(FundTarget Closed, FundTarget? Next);

/// <summary>
/// UC-037: the cost was paid, so the active cycle closes in the paid month and, for a yearly goal, the next one starts the month after,
/// due 12 months later, in the same transaction (C9). Closing is its own call: a bill in the due month may be only part of the cost.
/// </summary>
public sealed class CloseCycleService(TakamuraDbContext db, BudgetAccess access, BalanceCalculator balances, TimeProvider time)
{
    public async Task<Result<ClosedCycle>> Handle(CloseCycleInput input, CancellationToken cancellationToken)
    {
        var now = Calendar.ThisMonth(time);
        var paid = YearMonth.Create(input.PaidYear ?? 0, input.PaidMonth ?? 0, "Paid")
            .Bind(p => p > now ? Result.Fail<YearMonth>("Paid month must not be in the future") : p);
        if (paid.IsFailed)
        {
            return paid.ToResult();
        }

        SinkingFundTarget? next = null;
        async Task<Result> Close(SinkingFundTarget target)
        {
            var fits = Fits(target, paid.Value);
            next = fits.IsSuccess ? target.Close(paid.Value) : null;
            if (next is not null)
            {
                // The closed cycle leaves the one-active-cycle index before the next one enters it.
                await db.SaveChangesAsync(cancellationToken);
                db.SinkingFundTargets.Add(next);
            }

            return fits;
        }

        var closed = await FundTargets.WriteActive(db, access, input.SubCategoryId, input.IfMatch, Close, cancellationToken);
        return closed.IsFailed ? closed.ToResult() : await Read(closed.Value, next, now, cancellationToken);
    }

    private static Result Fits(SinkingFundTarget target, YearMonth paid)
    {
        var errors = new List<string>();
        if (paid < target.Start)
        {
            errors.Add("Paid month must not be before the start month");
        }

        // Stops closing the wrong cycle (UC-037).
        if (paid < target.Due.Plus(-3))
        {
            errors.Add("Paid month must be within 3 months of the due month");
        }

        return errors.Count > 0 ? Result.Fail(errors) : Result.Ok();
    }

    private async Task<ClosedCycle> Read(SinkingFundTarget closed, SinkingFundTarget? next, YearMonth now, CancellationToken cancellationToken)
    {
        var fund = await db.SubCategories.Where(s => s.Id == closed.SubCategoryId).Select(s => s.Description).SingleAsync(cancellationToken);
        return new ClosedCycle(
            await FundTargets.Read(balances, closed, fund, now, cancellationToken),
            next is null ? null : await FundTargets.Read(balances, next, fund, now, cancellationToken));
    }
}
