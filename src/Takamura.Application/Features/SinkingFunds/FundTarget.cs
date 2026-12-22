using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Features.Balances;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Features.Categories;
using FluentResults;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.SinkingFunds;

/// <summary>A cycle as UC-034 shows it, in dollars (C2): status, suggestion and what is left are for the current month (catalog §4.5).</summary>
public sealed record FundTarget(
    int SubCategoryId,
    string SubCategory,
    decimal TargetAmount,
    int StartYear,
    int StartMonth,
    int DueYear,
    int DueMonth,
    Recurrence Recurrence,
    FundStatus Status,
    decimal SuggestedContribution,
    decimal Remaining,
    string RowVersion) : IVersioned
{
    /// <summary>True when the write created the cycle: 201 instead of 200.</summary>
    [JsonIgnore]
    public bool Created { get; init; }
}

/// <summary>What the target actions share: their messages, the active cycle of an envelope and how a cycle is read.</summary>
internal static class FundTargets
{
    public const string SubCategoryMissing = "SubCategory does not exist";

    public static readonly RowMessages Messages = new("Sinking-fund target does not exist", "Sinking-fund target was changed by someone else");

    public static IQueryable<SinkingFundTarget> Active(TakamuraDbContext db, int subCategoryId) =>
        db.SinkingFundTargets.Where(t => t.SubCategoryId == subCategoryId && t.State == CycleState.Active);

    /// <summary>
    /// Changes or deletes the active cycle of an envelope, also of an archived fund (C12): 404 for an envelope the caller can't see (C1),
    /// then <see cref="BudgetAccess.CanWrite"/>, then 404 with no active cycle, then the version read (C10) and <paramref name="change"/>.
    /// </summary>
    public static async Task<Result<SinkingFundTarget>> WriteActive(
        TakamuraDbContext db, BudgetAccess access, int subCategoryId, string? ifMatch, Func<SinkingFundTarget, Task<Result>> change, CancellationToken cancellationToken)
    {
        var allowed = await access.CanWriteRow(CategoryRules.BudgetOf(db, subCategoryId), SubCategoryMissing, cancellationToken);
        if (allowed.IsFailed)
        {
            return allowed.ToResult();
        }

        var id = await Active(db, subCategoryId).Select(t => (int?)t.Id).SingleOrDefaultAsync(cancellationToken);
        return id is null
            ? Result.Fail(new NotFoundError(Messages.Missing))
            : await access.WriteRow(id.Value, Messages, ifMatch, change, cancellationToken);
    }

    public static async Task<FundTarget> Read(BalanceCalculator balances, SinkingFundTarget target, string subCategory, YearMonth now, CancellationToken cancellationToken)
    {
        var ledger = await balances.Envelopes(target.BudgetId, now, cancellationToken);
        var fund = FundProgress.Of(target.Cycle, ledger.Month(target.SubCategoryId, now), now);
        return new FundTarget(
            target.SubCategoryId, subCategory, target.TargetAmount, target.StartYear, target.StartMonth, target.DueYear, target.DueMonth, target.Recurrence,
            fund.Status, fund.SuggestedContribution, fund.Remaining, RowVersions.Format(target.RowVersion));
    }
}
