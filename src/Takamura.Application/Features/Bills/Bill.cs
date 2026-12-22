using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Takamura.Application.Common;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Features.Categories;
using Takamura.Application.Features.ScheduledBills;

namespace Takamura.Application.Features.Bills;

/// <summary>The two currencies (DEC-016): budgets are in dollars; only bills may be in córdobas (C2).</summary>
public enum Currency
{
    USD,
    NIO,
}

/// <summary>A receipt's header (DEC-021): its total is the sum of its lines (DEC-015), never stored.</summary>
public sealed class Bill : EntityBase, IBudgetRow
{
    public const int MaxLines = 100;

    private Bill(int budgetId, DateOnly date, string merchant, string description, Currency currency, int? scheduledBillId)
    {
        BudgetId = budgetId;
        ScheduledBillId = scheduledBillId;
        Date = date;
        Merchant = merchant;
        Description = description;
        Currency = currency;
    }

    public int BudgetId { get; private set; }

    public Budget Budget { get; private set; } = null!;

    public DateOnly Date { get; private set; }

    public string Merchant { get; private set; }

    public string Description { get; private set; }

    public Currency Currency { get; private set; }

    public ICollection<BillLine> Lines { get; private set; } = [];

    /// <summary>The schedule that recorded it (UC-030), at most once per date; null when recorded by hand.</summary>
    public int? ScheduledBillId { get; private set; }

    /// <summary>The header and its lines, numbered in the order given, saved together (C9).</summary>
    public static Bill Create(
        int budgetId, DateOnly date, string merchant, string description, Currency currency, IEnumerable<NewBillLine> lines, int? scheduledBillId = null)
    {
        var bill = new Bill(budgetId, date, merchant, description, currency, scheduledBillId);
        bill.Number(lines);
        return bill;
    }

    /// <summary>
    /// UC-026: a new header and a new set of lines, so the lines always add up (lines are never edited one by one).
    /// The caller removes the old lines from the context first: they have no history of their own.
    /// </summary>
    public void Replace(DateOnly date, string merchant, string description, Currency currency, IEnumerable<NewBillLine> lines)
    {
        (Date, Merchant, Description, Currency) = (date, merchant, description, currency);
        Lines.Clear();
        Number(lines);
    }

    private void Number(IEnumerable<NewBillLine> lines)
    {
        var position = 0;
        foreach (var line in lines)
        {
            Lines.Add(new BillLine(++position, line.SubCategoryId, line.Description, line.Quantity, line.Amount));
        }
    }
}

public sealed record NewBillLine(int SubCategoryId, decimal Amount, string? Description, decimal? Quantity);

/// <summary>What a line of a bill or of a scheduled bill holds (UC-025, UC-030): one amount on its envelope, in the header's currency.</summary>
public abstract class BillLineBase
{
    protected BillLineBase(int position, int subCategoryId, string? description, decimal? quantity, decimal originalAmount)
    {
        Position = position;
        SubCategoryId = subCategoryId;
        Description = description;
        Quantity = quantity;
        OriginalAmount = originalAmount;
    }

    public int Id { get; private set; }

    public int Position { get; private set; }

    public int SubCategoryId { get; private set; }

    public SubCategory SubCategory { get; private set; } = null!;

    public string? Description { get; private set; }

    public decimal? Quantity { get; private set; }

    public decimal OriginalAmount { get; private set; }
}

/// <summary>One amount on its envelope, in the bill's currency (DEC-015, DEC-022). Part of its bill: no history of its own.</summary>
public sealed class BillLine : BillLineBase
{
    internal BillLine(int position, int subCategoryId, string? description, decimal? quantity, decimal originalAmount)
        : base(position, subCategoryId, description, quantity, originalAmount)
    {
    }

    public int BillId { get; private set; }

    public Bill Bill { get; private set; } = null!;
}

public sealed class BillConfiguration : IEntityTypeConfiguration<Bill>
{
    public void Configure(EntityTypeBuilder<Bill> builder)
    {
        builder.ToTable("Bills");
        builder.Property(b => b.Currency).HasColumnName("CurrencyCode").HasMaxLength(3);
        builder.HasOne(b => b.Budget).WithMany().HasForeignKey(b => b.BudgetId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(b => b.Lines).WithOne(l => l.Bill).HasForeignKey(l => l.BillId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(b => new { b.BudgetId, b.Date });

        // UC-030: a re-run or a second instance never records a schedule's bill twice; a deleted one still counts.
        builder.HasOne<ScheduledBill>().WithMany().HasForeignKey(b => b.ScheduledBillId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(b => new { b.ScheduledBillId, b.Date }).IsUnique().HasFilter("[ScheduledBillId] IS NOT NULL");
    }
}

public sealed class BillLineConfiguration : IEntityTypeConfiguration<BillLine>
{
    public void Configure(EntityTypeBuilder<BillLine> builder)
    {
        builder.ToTable("BillLines", t => t.HasCheckConstraint("CK_BillLines_OriginalAmount", "[OriginalAmount] > 0"));
        builder.Property(l => l.Quantity).HasPrecision(18, 3);
        builder.HasOne(l => l.SubCategory).WithMany().HasForeignKey(l => l.SubCategoryId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(l => new { l.BillId, l.Position }).IsUnique();
        builder.HasIndex(l => l.SubCategoryId);
    }
}
