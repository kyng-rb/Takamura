using FluentResults;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Features.Balances;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.Categories;

/// <summary>What changing and deleting categories and subcategories share (UC-011).</summary>
internal static class CategoryRules
{
    public static readonly RowMessages Category = new("Category does not exist", "Category was changed by someone else");

    public static readonly RowMessages SubCategory = new("SubCategory does not exist", "SubCategory was changed by someone else");

    public const string CategoryTwin = "A category with this description already exists";

    public const string SubCategoryTwin = "This category already has a subcategory with this description";

    /// <summary>Only what was sent is checked: a field left out keeps its value. All errors together (C8).</summary>
    public static List<string> Validate(string? description, int? sortOrder, string? icon)
    {
        var errors = description is null ? [] : Text.Required(description, "Description").Errors.Select(e => e.Message).ToList();
        errors.AddRange(sortOrder < 1 ? ["Sort order must be greater than 0"] : []);
        errors.AddRange(Icons.Parse(icon).Errors.Select(e => e.Message));
        return errors;
    }

    /// <summary>The icon after a change: null keeps it and blank takes it away (DEC-023). Already checked by <see cref="Validate"/>.</summary>
    public static string? Icon(string? current, string? sent) => sent is null ? current : Icons.Parse(sent).Value;

    /// <summary>A budget's categories in their current order, tracked, for <see cref="SortOrders"/>.</summary>
    public static Task<List<Category>> Siblings(TakamuraDbContext db, Category category, CancellationToken cancellationToken) =>
        db.Categories.Where(c => c.BudgetId == category.BudgetId).OrderBy(c => c.SortOrder).ThenBy(c => c.Description).ThenBy(c => c.Id).ToListAsync(cancellationToken);

    /// <summary>A category's subcategories in their current order, tracked, for <see cref="SortOrders"/>.</summary>
    public static Task<List<SubCategory>> Siblings(TakamuraDbContext db, int categoryId, CancellationToken cancellationToken) =>
        db.SubCategories.Where(s => s.CategoryId == categoryId).OrderBy(s => s.SortOrder).ThenBy(s => s.Description).ThenBy(s => s.Id).ToListAsync(cancellationToken);

    public static IQueryable<int?> BudgetOf(TakamuraDbContext db, int subCategoryId) =>
        db.SubCategories.Where(s => s.Id == subCategoryId).Select(s => (int?)s.Category.BudgetId);

    /// <summary>
    /// UC-011 A1, for every envelope at once so a category is archived all or nothing (A2): no allocation after the current
    /// month (C5) and nothing available in it. Each failing envelope is named with each reason.
    /// </summary>
    public static async Task<Result> CanArchive(
        TakamuraDbContext db, BalanceCalculator balances, int budgetId, IReadOnlyList<SubCategory> envelopes, YearMonth now, CancellationToken cancellationToken)
    {
        var ids = envelopes.Select(s => s.Id).ToList();
        var later = await db.Allocations
            .Where(a => ids.Contains(a.SubCategoryId) && (a.Year > now.Year || (a.Year == now.Year && a.Month > now.Month)))
            .Select(a => a.SubCategoryId).Distinct().ToListAsync(cancellationToken);
        var ledger = await balances.Envelopes(budgetId, now, cancellationToken);
        var errors = envelopes.SelectMany(s => Reasons(s, ledger.Month(s.Id, now).Available, later.Contains(s.Id), now)).ToList();
        return errors.Count > 0 ? Result.Fail(errors) : Result.Ok();
    }

    /// <summary>UC-011 A4: an envelope any money row points at (catalog §4.1) is archived, not deleted.</summary>
    public static async Task<Result> CanDelete(TakamuraDbContext db, IReadOnlyList<SubCategory> envelopes, CancellationToken cancellationToken)
    {
        var ids = envelopes.Select(s => s.Id).ToList();
        var used = await db.Allocations.Where(a => ids.Contains(a.SubCategoryId)).Select(a => a.SubCategoryId)
            .Union(db.BillLines.Where(l => ids.Contains(l.SubCategoryId)).Select(l => l.SubCategoryId))
            .Union(db.SinkingFundTargets.Where(t => ids.Contains(t.SubCategoryId)).Select(t => t.SubCategoryId))
            .ToListAsync(cancellationToken);
        var errors = envelopes.Where(s => used.Contains(s.Id)).Select(s => $"SubCategory {s.Description} has records; archive it instead").ToList();
        return errors.Count > 0 ? Result.Fail(errors) : Result.Ok();
    }

    private static IEnumerable<string> Reasons(SubCategory envelope, decimal available, bool hasLaterAllocations, YearMonth now)
    {
        if (available != 0)
        {
            yield return $"SubCategory {envelope.Description} still has {Money.Format(available)} available; lower its allocations first";
        }

        if (hasLaterAllocations)
        {
            yield return $"SubCategory {envelope.Description} has allocations after {now}; remove them first";
        }
    }
}
