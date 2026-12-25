using FluentResults;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Features.Balances;
using Takamura.Application.Features.BillImages;
using Takamura.Application.Features.ExchangeRates;
using Takamura.Application.Features.Users;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.Bills.Retrieve;

public sealed record RetrieveBillInput(int BillId);

/// <summary>A line: <see cref="Amount"/> in dollars, null when the bill's rate is missing; <see cref="OriginalAmount"/> in the bill's currency.</summary>
public sealed record BillDetailLine(
    int Position, int SubCategoryId, string SubCategory, int CategoryId, string Category, string? Description, decimal? Quantity, decimal? Amount, decimal OriginalAmount);

public sealed record SubCategoryAmount(int SubCategoryId, string SubCategory, int CategoryId, string Category, decimal? Amount);

public sealed record CategoryAmount(int CategoryId, string Category, decimal? Amount);

/// <summary>UC-029's detail: <see cref="Currency"/> applies to the dollar amounts, <see cref="OriginalCurrency"/> to the original ones (C3).</summary>
public sealed record BillDetail(
    int Id,
    DateOnly Date,
    string Merchant,
    string Description,
    string Currency,
    Currency OriginalCurrency,
    decimal OriginalTotal,
    decimal? Total,
    bool MissingRate,
    Author? CreatedBy,
    string RowVersion,
    IReadOnlyList<BillDetailLine> Lines,
    IReadOnlyList<BillImageSummary> Images,
    IReadOnlyList<SubCategoryAmount> BySubCategory,
    IReadOnlyList<CategoryAmount> ByCategory) : IVersioned;

/// <summary>UC-029: one bill with its lines in the order sent, and what each envelope and category got, largest first; for any member.</summary>
public sealed class RetrieveBillService(TakamuraDbContext db)
{
    public async Task<Result<BillDetail>> Handle(RetrieveBillInput input, CancellationToken cancellationToken)
    {
        var bill = await db.Bills.AsNoTracking()
            .Where(b => b.Id == input.BillId)
            .Select(b => new
            {
                b.Id,
                b.Date,
                b.Merchant,
                b.Description,
                b.Currency,
                b.RowVersion,
                Author = db.Users.Where(u => u.Id == b.CreatedByUserId).Select(u => new Author(u.Id, u.DisplayName)).SingleOrDefault(),
                Lines = b.Lines.OrderBy(l => l.Position).Select(l => new
                {
                    l.Position, l.SubCategoryId, SubCategory = l.SubCategory.Description, l.SubCategory.CategoryId, Category = l.SubCategory.Category.Description,
                    l.Description, l.Quantity, l.OriginalAmount,
                }).ToList(),
                Images = db.BillImages.Where(i => i.BillId == b.Id).OrderBy(i => i.Position)
                    .Select(i => new { i.Id, i.Position, i.ContentType, i.Size, i.RowVersion }).ToList(),
            })
            .SingleOrDefaultAsync(cancellationToken);
        if (bill is null)
        {
            return Result.Fail(new NotFoundError("Bill does not exist"));
        }

        var originals = bill.Lines.Select(l => l.OriginalAmount).ToList();
        var usd = (await ExchangeRateResolver.Table(db, cancellationToken)).ToUsd(bill.Currency, bill.Date, originals);
        var lines = bill.Lines.Select((l, i) => new BillDetailLine(
            l.Position, l.SubCategoryId, l.SubCategory, l.CategoryId, l.Category, l.Description, l.Quantity, usd?[i], l.OriginalAmount)).ToList();
        var images = bill.Images.Select(i => new BillImageSummary(i.Id, i.Position, i.ContentType, i.Size, RowVersions.Format(i.RowVersion))).ToList();
        return new BillDetail(
            bill.Id, bill.Date, bill.Merchant, bill.Description, "USD", bill.Currency, originals.Sum(), usd?.Sum(), usd is null, bill.Author,
            RowVersions.Format(bill.RowVersion), lines, images, BySubCategory(lines), ByCategory(lines));
    }

    private static List<SubCategoryAmount> BySubCategory(List<BillDetailLine> lines) => [.. lines
        .GroupBy(l => (l.SubCategoryId, l.SubCategory, l.CategoryId, l.Category))
        .OrderByDescending(g => g.Sum(l => l.OriginalAmount))
        .Select(g => new SubCategoryAmount(g.Key.SubCategoryId, g.Key.SubCategory, g.Key.CategoryId, g.Key.Category, g.Sum(l => l.Amount)))];

    private static List<CategoryAmount> ByCategory(List<BillDetailLine> lines) => [.. lines
        .GroupBy(l => (l.CategoryId, l.Category))
        .OrderByDescending(g => g.Sum(l => l.OriginalAmount))
        .Select(g => new CategoryAmount(g.Key.CategoryId, g.Key.Category, g.Sum(l => l.Amount)))];
}
