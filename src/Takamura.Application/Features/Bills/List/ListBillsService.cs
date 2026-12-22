using FluentResults;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Features.Balances;
using Takamura.Application.Features.Budgets;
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
        if (errors.Count > 0)
        {
            return Result.Fail(errors);
        }

        var allowed = await access.CanRead(input.BudgetId, cancellationToken);
        var known = allowed.IsFailed ? allowed : await Known(input, cancellationToken);
        return known.IsFailed ? known : await Read(input, currency.Value, cancellationToken);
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
        var errors = new List<string>();
        if (input.CreatedBy is { } member && !await db.BudgetMembers.AnyAsync(m => m.BudgetId == input.BudgetId && m.UserId == member, cancellationToken))
        {
            errors.Add("Member does not exist");
        }

        if (input.CategoryId is { } category && !await db.Categories.AnyAsync(c => c.Id == category && c.BudgetId == input.BudgetId, cancellationToken))
        {
            errors.Add("Category does not exist");
        }

        if (input.SubCategoryId is { } subCategory && !await db.SubCategories.AnyAsync(s => s.Id == subCategory && s.Category.BudgetId == input.BudgetId, cancellationToken))
        {
            errors.Add("SubCategory does not exist");
        }

        return errors.Count > 0 ? Result.Fail(errors) : Result.Ok();
    }

    private IQueryable<Bill> Matching(ListBillsInput input, Currency? currency)
    {
        var bills = db.Bills.AsNoTracking().Where(b => b.BudgetId == input.BudgetId);
        bills = input.From is { } from ? bills.Where(b => b.Date >= from) : bills;
        bills = input.To is { } to ? bills.Where(b => b.Date <= to) : bills;
        bills = currency is { } original ? bills.Where(b => b.Currency == original) : bills;
        bills = input.CreatedBy is { } member ? bills.Where(b => b.CreatedByUserId == member) : bills;
        bills = input.Merchant?.Trim() is { Length: > 0 } merchant ? bills.Where(b => b.Merchant.Contains(merchant)) : bills;
        bills = input.Search?.Trim() is { Length: > 0 } search
            ? bills.Where(b => b.Merchant.Contains(search) || b.Description.Contains(search) || b.Lines.Any(l => l.Description != null && l.Description.Contains(search)))
            : bills;
        bills = input.CategoryId is { } category ? bills.Where(b => b.Lines.Any(l => l.SubCategory.CategoryId == category)) : bills;
        return input.SubCategoryId is { } subCategory ? bills.Where(b => b.Lines.Any(l => l.SubCategoryId == subCategory)) : bills;
    }

    private async Task<BillList> Read(ListBillsInput input, Currency? currency, CancellationToken cancellationToken)
    {
        var bills = await Matching(input, currency)
            .Select(b => new Row(
                b.Id, b.Date, b.Merchant, b.Description, b.Currency, b.CreatedByUserId, b.RowVersion,
                b.Lines.OrderBy(l => l.Position).Select(l => new RowLine(l.SubCategoryId, l.SubCategory.CategoryId, l.OriginalAmount)).ToList()))
            .ToListAsync(cancellationToken);
        var rates = await BalanceCalculator.Rates(cancellationToken);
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
