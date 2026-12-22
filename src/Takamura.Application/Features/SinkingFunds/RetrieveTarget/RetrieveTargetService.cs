using FluentResults;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Features.Balances;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.SinkingFunds.RetrieveTarget;

public sealed record RetrieveTargetInput(int SubCategoryId);

/// <summary>UC-034: the active cycle of a sinking fund, for any member (C1).</summary>
public sealed class RetrieveTargetService(TakamuraDbContext db, BalanceCalculator balances, TimeProvider time)
{
    public async Task<Result<FundTarget>> Handle(RetrieveTargetInput input, CancellationToken cancellationToken)
    {
        var fund = await db.SubCategories.Where(s => s.Id == input.SubCategoryId).Select(s => s.Description).SingleOrDefaultAsync(cancellationToken);
        if (fund is null)
        {
            return Result.Fail(new NotFoundError(FundTargets.SubCategoryMissing));
        }

        var target = await FundTargets.Active(db, input.SubCategoryId).AsNoTracking().SingleOrDefaultAsync(cancellationToken);
        return target is null
            ? Result.Fail(new NotFoundError(FundTargets.Messages.Missing))
            : await FundTargets.Read(balances, target, fund, Calendar.ThisMonth(time), cancellationToken);
    }
}
