using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Takamura.Application.Common;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Features.Categories;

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

    private Bill(int budgetId, DateOnly date, string merchant, string description, Currency currency)
    {
        BudgetId = budgetId;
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

    /// <summary>The header and its lines, numbered in the order given, saved together (C9).</summary>
    public static Bill Create(int budgetId, DateOnly date, string merchant, string description, Currency currency, IEnumerable<NewBillLine> lines)
    {
        var bill = new Bill(budgetId, date, merchant, description, currency);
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

/// <summary>One amount on its envelope, in the bill's currency (DEC-015, DEC-022). Part of its bill: no history of its own.</summary>
public sealed class BillLine
{
    internal BillLine(int position, int subCategoryId, string? description, decimal? quantity, decimal originalAmount)
    {
        Position = position;
        SubCategoryId = subCategoryId;
        Description = description;
        Quantity = quantity;
        OriginalAmount = originalAmount;
    }

    public int Id { get; private set; }

    public int BillId { get; private set; }

    public Bill Bill { get; private set; } = null!;

    public int Position { get; private set; }

    public int SubCategoryId { get; private set; }

    public SubCategory SubCategory { get; private set; } = null!;

    public string? Description { get; private set; }

    public decimal? Quantity { get; private set; }

    public decimal OriginalAmount { get; private set; }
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
