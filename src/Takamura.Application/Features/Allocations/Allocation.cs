using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Takamura.Application.Common;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Features.Categories;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.Allocations;

/// <summary>Outcome or Saving, read from the subcategory type and never stored (UC-012, DEC-018).</summary>
public enum AllocationType
{
    Outcome,
    Saving,
}

/// <summary>Planned money for one envelope in exactly one month (README Rule 1, DEC-005, UC-019). An amount of 0 is no allocation.</summary>
public sealed class Allocation : EntityBase, IBudgetRow
{
    private Allocation(int budgetId, int subCategoryId, int year, int month, decimal amount, string? description)
    {
        BudgetId = budgetId;
        SubCategoryId = subCategoryId;
        Year = year;
        Month = month;
        Amount = amount;
        Description = description;
    }

    public int BudgetId { get; private set; }

    public Budget Budget { get; private set; } = null!;

    public int SubCategoryId { get; private set; }

    public SubCategory SubCategory { get; private set; } = null!;

    public int Year { get; private set; }

    public int Month { get; private set; }

    public decimal Amount { get; private set; }

    public string? Description { get; private set; }

    public static Allocation Create(int budgetId, int subCategoryId, YearMonth month, decimal amount, string? description) =>
        new(budgetId, subCategoryId, month.Year, month.Month, amount, description);

    public static AllocationType TypeOf(SubCategoryType type) => type == SubCategoryType.Regular ? AllocationType.Outcome : AllocationType.Saving;

    public void Change(decimal amount, string? description) => (Amount, Description) = (amount, description);
}

public sealed class AllocationConfiguration : IEntityTypeConfiguration<Allocation>
{
    public void Configure(EntityTypeBuilder<Allocation> builder)
    {
        builder.ToTable("Allocations", t => t.HasCheckConstraint("CK_Allocations_Amount", "[Amount] > 0"));
        builder.HasOne(a => a.Budget).WithMany().HasForeignKey(a => a.BudgetId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(a => a.SubCategory).WithMany().HasForeignKey(a => a.SubCategoryId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(a => new { a.SubCategoryId, a.Year, a.Month }).IsUnique().HasFilter(TakamuraDbContext.NotDeletedSql);
        builder.HasIndex(a => new { a.BudgetId, a.Year, a.Month });
    }
}
