using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.Categories;

public sealed class CategoryConfiguration : IEntityTypeConfiguration<Category>
{
    public void Configure(EntityTypeBuilder<Category> builder)
    {
        builder.ToTable("Categories");
        builder.HasOne(c => c.Budget).WithMany().HasForeignKey(c => c.BudgetId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(c => c.SubCategories).WithOne(s => s.Category).HasForeignKey(s => s.CategoryId).OnDelete(DeleteBehavior.Restrict);
        builder.Property(c => c.Icon).HasMaxLength(Icons.MaxLength).IsUnicode(false);
        builder.HasIndex(c => new { c.BudgetId, c.Description }).IsUnique().HasFilter(TakamuraDbContext.NotDeletedSql);
    }
}

public sealed class SubCategoryConfiguration : IEntityTypeConfiguration<SubCategory>
{
    public void Configure(EntityTypeBuilder<SubCategory> builder)
    {
        builder.ToTable("SubCategories");
        builder.Property(s => s.Icon).HasMaxLength(Icons.MaxLength).IsUnicode(false);
        builder.HasIndex(s => new { s.CategoryId, s.Description }).IsUnique().HasFilter(TakamuraDbContext.NotDeletedSql);
    }
}
