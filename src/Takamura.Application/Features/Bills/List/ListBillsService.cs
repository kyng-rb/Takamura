using FluentResults;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Features.Balances;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Features.ExchangeRates;
using Takamura.Application.Features.Users;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.Bills.List;

public sealed record ListBillsInput(
    int BudgetId,
    DateOnly? From = null,
    DateOnly? To = null,
    int? CategoryId = null,
    int? SubCategoryId = null,
    string? Merchant = null,
    string? Search = null,
    string? OriginalCurrency = null,
    int? CreatedBy = null,
    int Page = 1,
    int PageSize = 50);

/// <summary><see cref="Total"/> is the whole bill, <see cref="Amount"/> its matching lines; both in dollars, null when the rate is missing.</summary>
public sealed record BillListItem(
    int Id,
    DateOnly Date,
    string Merchant,
    string Description,
    Currency OriginalCurrency,
    decimal OriginalTotal,
    decimal? Total,
    decimal? Amount,
    bool MissingRate,
    int LineCount,
    Author? CreatedBy,
    string RowVersion);

/// <summary><see cref="Spent"/> sums the matching lines of every matching bill, not just the page (UC-029).</summary>
public sealed record BillList(string Currency, IReadOnlyList<BillListItem> Items, int Page, int PageSize, int TotalCount, decimal Spent);

/// <summary>UC-029: the budget's bills, newest first, converted on read (C4, DEC-022), for any member.</summary>
public sealed class ListBillsService(TakamuraDbContext db, BudgetAccess access)
{
    public async Task<Result<BillList>> Handle(ListBillsInput input, CancellationToken cancellationToken)
    {
        var currency = input.OriginalCurrency is null ? Result.Ok<Currency?>(null) : BillFields.Currency(input.OriginalCurrency, "Original currency").Map(c => (Currency?)c);
        var errors = Filters.DateRange(input.From, input.To)
            .Concat(TooLong(input.Merchant, "Merchant")).Concat(TooLong(input.Search, "Search"))
            .Concat(currency.Errors.Select(e => e.Message)).Concat(Filters.Page(input.Page, input.PageSize)).ToList();
        return await access.Read(input.BudgetId, errors, () => KnownThenRead(input, currency.ValueOrDefault, cancellationToken), cancellationToken);
    }

    private async Task<Result<BillList>> KnownThenRead(ListBillsInput input, Currency? currency, CancellationToken cancellationToken)
    {
        var known = await Known(input, cancellationToken);
        return known.IsFailed ? known : await Read(input, currency, cancellationToken);
    }

    private static IEnumerable<string> TooLong(string? filter, string field)
    {
        if (filter?.Trim().Length > Text.MaxLength)
        {
            yield return $"{field} must be at most {Text.MaxLength} characters";
        }
    }

    // Filters that name rows must name rows of this budget.
    private async Task<Result> Known(ListBillsInput input, CancellationToken cancellationToken)
    {
        var budgetId = input.BudgetId;
        var checks = new (int? Id, Func<int, Task<bool>> Exists, string Missing)[]
        {
            (input.CreatedBy, id => db.BudgetMembers.AnyAsync(m => m.BudgetId == budgetId && m.UserId == id, cancellationToken), "Member does not exist"),
            (input.CategoryId, id => db.Categories.AnyAsync(c => c.Id == id && c.BudgetId == budgetId, cancellationToken), "Category does not exist"),
            (input.SubCategoryId, id => db.SubCategories.AnyAsync(s => s.Id == id && s.Category.BudgetId == budgetId, cancellationToken), "SubCategory does not exist"),
        };
        var errors = new List<string>();
        foreach (var (id, exists, missing) in checks.Where(c => c.Id is not null))
        {
            errors.AddRange(await exists(id!.Value) ? [] : [missing]);
        }

        return errors.Count > 0 ? Result.Fail(errors) : Result.Ok();
    }

    private IQueryable<Bill> Matching(ListBillsInput input, Currency? currency)
    {
        var merchant = input.Merchant?.Trim() ?? string.Empty;
        var search = input.Search?.Trim() ?? string.Empty;
        return db.Bills.AsNoTracking()
            .Where(b => b.BudgetId == input.BudgetId)
            .WhereIf(input.From is not null, b => b.Date >= input.From)
            .WhereIf(input.To is not null, b => b.Date <= input.To)
            .WhereIf(currency is not null, b => b.Currency == currency)
            .WhereIf(input.CreatedBy is not null, b => b.CreatedByUserId == input.CreatedBy)
            .WhereIf(merchant.Length > 0, b => b.Merchant.Contains(merchant))
            .WhereIf(search.Length > 0, b => b.Merchant.Contains(search) || b.Description.Contains(search) || b.Lines.Any(l => l.Description != null && l.Description.Contains(search)))
            .WhereIf(input.CategoryId is not null, b => b.Lines.Any(l => l.SubCategory.CategoryId == input.CategoryId))
            .WhereIf(input.SubCategoryId is not null, b => b.Lines.Any(l => l.SubCategoryId == input.SubCategoryId));
    }

    private async Task<BillList> Read(ListBillsInput input, Currency? currency, CancellationToken cancellationToken)
    {
        var bills = await Matching(input, currency)
            .Select(b => new Row(
                b.Id, b.Date, b.Merchant, b.Description, b.Currency, b.CreatedByUserId, b.RowVersion,
                b.Lines.OrderBy(l => l.Position).Select(l => new RowLine(l.SubCategoryId, l.SubCategory.CategoryId, l.OriginalAmount)).ToList()))
            .ToListAsync(cancellationToken);
        var rates = await ExchangeRateResolver.Table(db, cancellationToken);
        var items = bills.Select(b => Item(b, rates, input)).OrderByDescending(i => i.Date).ThenByDescending(i => i.Id).ToList();
        var page = items.Skip((input.Page - 1) * input.PageSize).Take(input.PageSize).ToList();
        var authorIds = page.Select(i => i.CreatedBy?.UserId).OfType<int>().Distinct().ToList();
        var authors = await db.Users.Where(u => authorIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => new Author(u.Id, u.DisplayName), cancellationToken);
        page = [.. page.Select(i => i with { CreatedBy = i.CreatedBy is { } author ? authors.GetValueOrDefault(author.UserId) : null })];
        return new BillList("USD", page, input.Page, input.PageSize, items.Count, items.Sum(i => i.Amount ?? 0));
    }

    private static BillListItem Item(Row bill, RateTable rates, ListBillsInput input)
    {
        var usd = rates.ToUsd(bill.Currency, bill.Date, [.. bill.Lines.Select(l => l.OriginalAmount)]);
        var matching = bill.Lines.Select((line, index) => (line, index))
            .Where(l => (input.CategoryId is null || l.line.CategoryId == input.CategoryId) && (input.SubCategoryId is null || l.line.SubCategoryId == input.SubCategoryId));
        return new BillListItem(
            bill.Id, bill.Date, bill.Merchant, bill.Description, bill.Currency, bill.Lines.Sum(l => l.OriginalAmount), usd?.Sum(),
            usd is null ? null : matching.Sum(l => usd[l.index]), usd is null, bill.Lines.Count,
            bill.CreatedByUserId is { } author ? new Author(author, string.Empty) : null, RowVersions.Format(bill.RowVersion));
    }

    private sealed record Row(int Id, DateOnly Date, string Merchant, string Description, Currency Currency, int? CreatedByUserId, ulong RowVersion, List<RowLine> Lines);

    private sealed record RowLine(int SubCategoryId, int CategoryId, decimal OriginalAmount);
}
