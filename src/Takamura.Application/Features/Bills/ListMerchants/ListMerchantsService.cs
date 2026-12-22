using FluentResults;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.Bills.ListMerchants;

public sealed record ListMerchantsInput(int BudgetId, string? Search);

public sealed record MerchantItem(string Merchant, int BillCount, DateOnly LastUsed);

public sealed record MerchantList(IReadOnlyList<MerchantItem> Items);

/// <summary>UC-029: merchants already used, for autocomplete: grouped ignoring case, written as on the latest bill, most used first.</summary>
public sealed class ListMerchantsService(TakamuraDbContext db, BudgetAccess access)
{
    public const int MaxItems = 50;

    public async Task<Result<MerchantList>> Handle(ListMerchantsInput input, CancellationToken cancellationToken)
    {
        var search = input.Search?.Trim();
        if (search?.Length > Text.MaxLength)
        {
            return Result.Fail($"Search must be at most {Text.MaxLength} characters");
        }

        var allowed = await access.CanRead(input.BudgetId, cancellationToken);
        if (allowed.IsFailed)
        {
            return allowed;
        }

        var bills = await db.Bills.AsNoTracking()
            .Where(b => b.BudgetId == input.BudgetId && (string.IsNullOrEmpty(search) || b.Merchant.Contains(search)))
            .Select(b => new { b.Merchant, b.Date, b.Id })
            .ToListAsync(cancellationToken);
        return new MerchantList([.. bills
            .GroupBy(b => b.Merchant.Trim().ToUpperInvariant())
            .Select(g => g.OrderByDescending(b => b.Date).ThenByDescending(b => b.Id).ToList())
            .Select(g => new MerchantItem(g[0].Merchant, g.Count, g[0].Date))
            .OrderByDescending(m => m.BillCount).ThenByDescending(m => m.LastUsed)
            .Take(MaxItems)]);
    }
}
