using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.Budgets;

public sealed class BudgetConfiguration : IEntityTypeConfiguration<Budget>
{
    public void Configure(EntityTypeBuilder<Budget> builder)
    {
        builder.ToTable("Budgets");

        // Budgets that already exist get the default too; as the sentinel it also lets 0 be saved as 0.
        builder.Property(b => b.HealthyRangePercent).HasDefaultValue(Budget.DefaultHealthyRangePercent).HasSentinel(Budget.DefaultHealthyRangePercent);
        builder.HasOne(b => b.Owner).WithMany().HasForeignKey(b => b.OwnerUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(b => b.Members).WithOne().HasForeignKey(m => m.BudgetId).OnDelete(DeleteBehavior.Restrict);

        // Two users may both call a budget "Casa"; one owner may not, ignoring case through the collation (NFR-DATA-06).
        builder.HasIndex(b => new { b.OwnerUserId, b.Title }).IsUnique().HasFilter(TakamuraDbContext.NotDeletedSql);
    }
}

public sealed class BudgetMemberConfiguration : IEntityTypeConfiguration<BudgetMember>
{
    public void Configure(EntityTypeBuilder<BudgetMember> builder)
    {
        builder.ToTable("BudgetMembers");
        builder.HasOne<Users.User>().WithMany().HasForeignKey(m => m.UserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(m => new { m.BudgetId, m.UserId }).IsUnique().HasFilter(TakamuraDbContext.NotDeletedSql);

        // Exactly one owner per budget, enforced by the database (catalog §7).
        builder.HasIndex(m => m.BudgetId, "IX_BudgetMembers_OneOwner").IsUnique()
            .HasFilter($"[Role] = '{nameof(BudgetRole.Owner)}' AND {TakamuraDbContext.NotDeletedSql}");
    }
}
