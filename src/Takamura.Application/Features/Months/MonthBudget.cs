using FluentResults;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Takamura.Application.Common;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.Months;

public enum MonthBudgetState
{
    Open,
    Closed,
}

/// <summary>What a month takes from the pool (UC-042, DEC-012); closed once assigned exactly (UC-043, DEC-013, C15).</summary>
public sealed class MonthBudget : EntityBase, IBudgetRow
{
    private MonthBudget(int budgetId, int year, int month, decimal amount)
    {
        BudgetId = budgetId;
        Year = year;
        Month = month;
        Amount = amount;
    }

    public int BudgetId { get; private set; }

    public Budget Budget { get; private set; } = null!;

    public int Year { get; private set; }

    public int Month { get; private set; }

    public YearMonth Period => new(Year, Month);

    public decimal Amount { get; private set; }

    public MonthBudgetState State { get; private set; }

    public DateTime? ClosedAt { get; private set; }

    public static MonthBudget Create(int budgetId, YearMonth month, decimal amount) => new(budgetId, month.Year, month.Month, amount);

    public void ChangeAmount(decimal amount) => Amount = amount;

    /// <summary>C15: a closed month's budget can't change, and its allocations change only by reassigning.</summary>
    public Result EnsureOpen() => State == MonthBudgetState.Closed ? Result.Fail($"{Period} is closed") : Result.Ok();

    public void Close(DateTime now)
    {
        if (State == MonthBudgetState.Open)
        {
            (State, ClosedAt) = (MonthBudgetState.Closed, now);
        }
    }

    public void Reopen() => (State, ClosedAt) = (MonthBudgetState.Open, null);
}

public sealed class MonthBudgetConfiguration : IEntityTypeConfiguration<MonthBudget>
{
    public void Configure(EntityTypeBuilder<MonthBudget> builder)
    {
        builder.ToTable("MonthBudgets", t => t.HasCheckConstraint("CK_MonthBudgets_Amount", "[Amount] > 0"));
        builder.Ignore(m => m.Period);
        builder.HasOne(m => m.Budget).WithMany().HasForeignKey(m => m.BudgetId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(m => new { m.BudgetId, m.Year, m.Month }).IsUnique().HasFilter(TakamuraDbContext.NotDeletedSql);
    }
}
