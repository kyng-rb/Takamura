using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Takamura.Application.Common;
using Takamura.Application.Features.Budgets;

namespace Takamura.Application.Features.PoolEntries;

/// <summary>Money into (+) or out of (−) the pool, always in dollars, in the month of its date (UC-017, DEC-016, DEC-020).</summary>
public sealed class PoolEntry : EntityBase, IBudgetRow
{
    private PoolEntry(int budgetId, DateOnly date, string description, decimal amount)
    {
        BudgetId = budgetId;
        Date = date;
        Description = description;
        Amount = amount;
    }

    public int BudgetId { get; private set; }

    public Budget Budget { get; private set; } = null!;

    public DateOnly Date { get; private set; }

    public string Description { get; private set; }

    public decimal Amount { get; private set; }

    public static PoolEntry Create(int budgetId, DateOnly date, string description, decimal amount) => new(budgetId, date, description, amount);

    /// <summary>UC-018: any field; the caller checked the pool first.</summary>
    public void Change(DateOnly date, string description, decimal amount) => (Date, Description, Amount) = (date, description, amount);
}

public sealed class PoolEntryConfiguration : IEntityTypeConfiguration<PoolEntry>
{
    public void Configure(EntityTypeBuilder<PoolEntry> builder)
    {
        builder.ToTable("PoolEntries", t => t.HasCheckConstraint("CK_PoolEntries_Amount", "[Amount] <> 0"));
        builder.HasOne(e => e.Budget).WithMany().HasForeignKey(e => e.BudgetId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(e => new { e.BudgetId, e.Date });
    }
}
