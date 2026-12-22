using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Takamura.Application.Common;
using Takamura.Application.Features.Bills;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.ExchangeRates;

/// <summary>
/// UC-007 (DEC-017): 1 USD = <see cref="Rate"/> NIO from <see cref="Date"/> on, for the whole application, not one budget.
/// One per date; written only by admins; bills in córdobas convert with it on read (DEC-022).
/// </summary>
public sealed class ExchangeRate : EntityBase
{
    public const int Decimals = 4;

    private ExchangeRate(DateOnly date, decimal rate) => (Date, Rate) = (date, rate);

    public DateOnly Date { get; private set; }

    public decimal Rate { get; private set; }

    public static ExchangeRate Create(DateOnly date, decimal rate) => new(date, rate);

    public void Replace(decimal rate) => Rate = rate;
}

public sealed class ExchangeRateConfiguration : IEntityTypeConfiguration<ExchangeRate>
{
    public void Configure(EntityTypeBuilder<ExchangeRate> builder)
    {
        builder.ToTable("ExchangeRates", t => t.HasCheckConstraint("CK_ExchangeRates_Rate", "[Rate] > 0"));
        builder.Property(r => r.Rate).HasPrecision(18, ExchangeRate.Decimals);
        builder.HasIndex(r => r.Date).IsUnique().HasFilter(TakamuraDbContext.NotDeletedSql);
    }
}

/// <summary>Loads the rates every conversion uses (UC-008, NFR-MAINT-01). The table is small: one row per day at most.</summary>
public static class ExchangeRateResolver
{
    public static async Task<RateTable> Table(TakamuraDbContext db, CancellationToken cancellationToken)
    {
        var rates = await db.ExchangeRates.AsNoTracking().Select(r => new { r.Date, r.Rate }).ToListAsync(cancellationToken);
        return new RateTable(rates.Select(r => KeyValuePair.Create(r.Date, r.Rate)));
    }

    /// <summary>A budget's bills in córdobas dated from <paramref name="first"/> (or the start) through <paramref name="last"/>: the ones a rate decides.</summary>
    public static Task<List<ForeignBill>> ForeignBills(TakamuraDbContext db, int budgetId, DateOnly? first, DateOnly last, CancellationToken cancellationToken) =>
        db.Bills.AsNoTracking()
            .Where(b => b.BudgetId == budgetId && b.Currency != Currency.USD && b.Date <= last && (first == null || b.Date >= first))
            .Select(b => new ForeignBill(b.Id, b.Date, b.Currency, b.Merchant, b.Lines.Sum(l => l.OriginalAmount)))
            .ToListAsync(cancellationToken);
}

/// <summary>A bill in córdobas, with its original total, as the reports that check rates list it.</summary>
public sealed record ForeignBill(int Id, DateOnly Date, Currency Currency, string Merchant, decimal OriginalTotal);
