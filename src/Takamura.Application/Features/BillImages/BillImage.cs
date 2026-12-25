using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Takamura.Application.Common;
using Takamura.Application.Features.Bills;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.BillImages;

/// <summary>A picture of a bill's receipt (UC-045): the row describes the file, which is in <see cref="BillImageStore"/> under its key (DEC-026).</summary>
public sealed class BillImage : EntityBase, IBudgetRow
{
    public const int MaxPerBill = 2;

    private BillImage(int budgetId, int billId, int position, string blobKey, string contentType, int size)
    {
        BudgetId = budgetId;
        BillId = billId;
        Position = position;
        BlobKey = blobKey;
        ContentType = contentType;
        Size = size;
    }

    public int BudgetId { get; private set; }

    public Budget Budget { get; private set; } = null!;

    public int BillId { get; private set; }

    public Bill Bill { get; private set; } = null!;

    public int Position { get; private set; }

    public string BlobKey { get; private set; }

    public string ContentType { get; private set; }

    public int Size { get; private set; }

    public static BillImage Create(int budgetId, int billId, int position, string blobKey, string contentType, int size) =>
        new(budgetId, billId, position, blobKey, contentType, size);
}

public sealed class BillImageConfiguration : IEntityTypeConfiguration<BillImage>
{
    public void Configure(EntityTypeBuilder<BillImage> builder)
    {
        builder.ToTable("BillImages", t => t.HasCheckConstraint("CK_BillImages_Position", $"[Position] BETWEEN 1 AND {BillImage.MaxPerBill}"));
        builder.Property(i => i.BlobKey).HasMaxLength(50).IsUnicode(false);
        builder.Property(i => i.ContentType).HasMaxLength(20).IsUnicode(false);
        builder.HasOne(i => i.Budget).WithMany().HasForeignKey(i => i.BudgetId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(i => i.Bill).WithMany().HasForeignKey(i => i.BillId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(i => new { i.BillId, i.Position }).IsUnique().HasFilter(TakamuraDbContext.NotDeletedSql);
        builder.HasIndex(i => i.BlobKey).IsUnique();
    }
}
