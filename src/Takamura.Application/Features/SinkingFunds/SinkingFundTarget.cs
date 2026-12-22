using FluentResults;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Takamura.Application.Common;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Features.Categories;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.SinkingFunds;

/// <summary>None: one cost, then the fund is done. Yearly: closing the cycle starts the next one, 12 months later (UC-037).</summary>
public enum Recurrence
{
    None,
    Yearly,
}

public enum CycleState
{
    Active,
    Closed,
}

/// <summary>
/// One cycle of a sinking fund's goal (UC-034): an amount due in a month. Each cycle is its own row, so a past cycle keeps
/// its numbers once closed (UC-037, catalog §4.5). At most one is active per envelope.
/// </summary>
public sealed class SinkingFundTarget : EnvelopeRow
{
    private SinkingFundTarget()
    {
    }

    private SinkingFundTarget(int budgetId, int subCategoryId, decimal targetAmount, YearMonth start, YearMonth due, Recurrence recurrence)
        : base(budgetId, subCategoryId)
    {
        Plan(targetAmount, start, due, recurrence);
    }

    public decimal TargetAmount { get; private set; }

    public int StartYear { get; private set; }

    public int StartMonth { get; private set; }

    public int DueYear { get; private set; }

    public int DueMonth { get; private set; }

    public Recurrence Recurrence { get; private set; }

    public CycleState State { get; private set; }

    public int? ClosedYear { get; private set; }

    public int? ClosedMonth { get; private set; }

    public YearMonth Start => new(StartYear, StartMonth);

    public YearMonth Due => new(DueYear, DueMonth);

    public YearMonth? Closed => ClosedYear is { } year && ClosedMonth is { } month ? new YearMonth(year, month) : null;

    public FundCycle Cycle => new(TargetAmount, Start, Due, Recurrence, State);

    public static SinkingFundTarget Create(int budgetId, int subCategoryId, decimal targetAmount, YearMonth start, YearMonth due, Recurrence recurrence) =>
        new(budgetId, subCategoryId, targetAmount, start, due, recurrence);

    /// <summary>UC-034: replacing an active cycle re-plans the same goal in place.</summary>
    public void Plan(decimal targetAmount, YearMonth start, YearMonth due, Recurrence recurrence) =>
        (TargetAmount, StartYear, StartMonth, DueYear, DueMonth, Recurrence) = (targetAmount, start.Year, start.Month, due.Year, due.Month, recurrence);

    /// <summary>UC-037: the cost was paid in <paramref name="paid"/>. A yearly goal answers the next cycle: same amount, due 12 months later.</summary>
    public SinkingFundTarget? Close(YearMonth paid)
    {
        (State, ClosedYear, ClosedMonth) = (CycleState.Closed, paid.Year, paid.Month);
        return Recurrence == Recurrence.Yearly
            ? new SinkingFundTarget(BudgetId, SubCategoryId, TargetAmount, paid.Next(), Due.Plus(12), Recurrence)
            : null;
    }

    /// <summary>A closed cycle covers its months from start to the month it was paid (UC-036); an active one covers none yet.</summary>
    public bool Covers(YearMonth month) => Start <= month && month <= Closed;
}

public sealed class SinkingFundTargetConfiguration : IEntityTypeConfiguration<SinkingFundTarget>
{
    public void Configure(EntityTypeBuilder<SinkingFundTarget> builder)
    {
        builder.ToTable("SinkingFundTargets", t => t.HasCheckConstraint("CK_SinkingFundTargets_TargetAmount", "[TargetAmount] > 0"));
        builder.Ignore(t => t.Start);
        builder.Ignore(t => t.Due);
        builder.Ignore(t => t.Closed);
        builder.Ignore(t => t.Cycle);
        builder.HasOne(t => t.Budget).WithMany().HasForeignKey(t => t.BudgetId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(t => t.SubCategory).WithMany().HasForeignKey(t => t.SubCategoryId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(t => t.SubCategoryId).IsUnique()
            .HasFilter($"[{nameof(SinkingFundTarget.State)}] = '{nameof(CycleState.Active)}' AND {TakamuraDbContext.NotDeletedSql}");
        builder.HasIndex(t => t.BudgetId);
    }
}
