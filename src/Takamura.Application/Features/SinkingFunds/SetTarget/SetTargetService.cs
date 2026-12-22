using FluentResults;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Features.Balances;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Features.Categories;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.SinkingFunds.SetTarget;

public sealed record SetTargetInput(
    int SubCategoryId, decimal? TargetAmount, int? DueYear, int? DueMonth, string? Recurrence, int? StartYear, int? StartMonth, string? IfMatch);

/// <summary>
/// UC-034: creates the active cycle of a sinking fund, or re-plans it in place with the version read (C10).
/// A start left out is the current month in GMT-6 (C5).
/// </summary>
public sealed class SetTargetService(TakamuraDbContext db, BudgetAccess access, BalanceCalculator balances, TimeProvider time)
{
    public async Task<Result<FundTarget>> Handle(SetTargetInput input, CancellationToken cancellationToken)
    {
        var now = Calendar.ThisMonth(time);
        var plan = Validate(input, now);
        var budgetId = plan.IsFailed
            ? plan.ToResult<int>()
            : await access.CanWriteRow(CategoryRules.BudgetOf(db, input.SubCategoryId), FundTargets.SubCategoryMissing, cancellationToken);
        return budgetId.IsFailed ? budgetId.ToResult() : await Set(budgetId.Value, input.SubCategoryId, plan.Value, input.IfMatch, now, cancellationToken);
    }

    private static Result<FundCycle> Validate(SetTargetInput input, YearMonth now)
    {
        var amount = Money.Amount(input.TargetAmount, a => a > 0, "must be greater than 0", field: "Target amount");
        var months = Months(input, now);
        var recurrence = EnumNames.Parse<Recurrence>(input.Recurrence, "Recurrence");
        var valid = Result.Merge(amount.ToResult(), months.ToResult(), recurrence.ToResult());
        return valid.IsFailed ? valid : new FundCycle(amount.Value, months.Value.Start, months.Value.Due, recurrence.Value, CycleState.Active);
    }

    // S ≤ D (catalog §4.5); the order is checked only once both months exist.
    private static Result<(YearMonth Start, YearMonth Due)> Months(SetTargetInput input, YearMonth now)
    {
        var due = YearMonth.Create(input.DueYear ?? 0, input.DueMonth ?? 0, "Due");
        var start = YearMonth.Create(input.StartYear ?? now.Year, input.StartMonth ?? now.Month, "Start");
        var both = Result.Merge(due.ToResult(), start.ToResult());
        return both.IsFailed ? both
            : due.Value < start.Value ? Result.Fail("Due month must not be before the start month")
            : (start.Value, due.Value);
    }

    private async Task<Result<FundTarget>> Set(int budgetId, int subCategoryId, FundCycle plan, string? ifMatch, YearMonth now, CancellationToken cancellationToken)
    {
        await using var transaction = await db.BeginBudgetWrite(budgetId, cancellationToken);
        var fund = await db.SubCategories.SingleAsync(s => s.Id == subCategoryId, cancellationToken);
        var existing = await FundTargets.Active(db, subCategoryId).SingleOrDefaultAsync(cancellationToken);
        var allowed = Check(fund, existing, ifMatch);
        if (allowed.IsFailed)
        {
            return allowed;
        }

        var target = existing ?? db.SinkingFundTargets.Add(SinkingFundTarget.Create(budgetId, subCategoryId, plan.TargetAmount, plan.Start, plan.Due, plan.Recurrence)).Entity;
        target.Plan(plan.TargetAmount, plan.Start, plan.Due, plan.Recurrence);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await FundTargets.Read(balances, target, fund.Description, now, cancellationToken) with { Created = existing is null };
    }

    // Only a sinking fund that is not archived takes a target (UC-012, C12); replacing names the version read (C10).
    private static Result Check(SubCategory fund, SinkingFundTarget? existing, string? ifMatch) => fund switch
    {
        { Type: not SubCategoryType.SinkingFund } => Result.Fail($"{fund.Description} is not a sinking fund"),
        { IsArchived: true } => Result.Fail($"SubCategory {fund.Description} is archived"),
        _ when existing is null => Result.Ok(),
        _ => RowVersions.Check(existing.RowVersion, ifMatch, FundTargets.Messages.Changed),
    };
}
