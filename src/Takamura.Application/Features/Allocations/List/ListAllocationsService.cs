using FluentResults;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Features.Categories;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.Allocations.List;

/// <summary>Year is required; without a month, the whole year. <see cref="IncludeEmpty"/> needs both.</summary>
public sealed record ListAllocationsInput(
    int BudgetId, int? Year, int? Month = null, int? SubCategoryId = null, int? CategoryId = null, string? Type = null, bool IncludeEmpty = false);

/// <summary>An envelope with no allocation that month comes with no id, amount 0 and no version (the planning screen, UC-019).</summary>
public sealed record AllocationRow(
    int? Id,
    string? Description,
    decimal Amount,
    int Month,
    int Year,
    AllocationType Type,
    int SubCategoryId,
    string SubCategory,
    SubCategoryType SubCategoryType,
    int CategoryId,
    string Category,
    string? RowVersion);

/// <summary>The totals come only for one month (catalog §4.3).</summary>
public sealed record AllocationList(string Currency, IReadOnlyList<AllocationRow> Allocations, decimal? Allocated, decimal? MonthBudget, decimal? LeftToAssign);

/// <summary>UC-024: allocations in the tree order of UC-010, for any member.</summary>
public sealed class ListAllocationsService(TakamuraDbContext db, BudgetAccess access)
{
    public async Task<Result<AllocationList>> Handle(ListAllocationsInput input, CancellationToken cancellationToken)
    {
        var filters = Validate(input);
        if (filters.IsFailed)
        {
            return filters.ToResult();
        }

        var allowed = await access.CanRead(input.BudgetId, cancellationToken);
        return allowed.IsFailed ? allowed : await Read(input, filters.Value, cancellationToken);
    }

    private static Result<SubCategoryType?> Validate(ListAllocationsInput input)
    {
        var errors = new List<IError>();
        if (input.Year is null)
        {
            errors.Add(new Error("Year is required"));
        }
        else
        {
            errors.AddRange(YearMonth.Create(input.Year.Value, input.Month ?? 1).Errors);
        }

        var type = input.Type is null ? Result.Ok<SubCategoryType?>(null) : SubCategoryTypes.ParseRequired(input.Type).Map(t => (SubCategoryType?)t);
        errors.AddRange(type.Errors);
        if (input.IncludeEmpty && input.Month is null)
        {
            errors.Add(new Error("Include empty needs year and month"));
        }

        return errors.Count > 0 ? Result.Fail(errors) : type;
    }

    private async Task<AllocationList> Read(ListAllocationsInput input, SubCategoryType? type, CancellationToken cancellationToken)
    {
        var envelopes = db.SubCategories.Where(s => s.Category.BudgetId == input.BudgetId);
        envelopes = input.SubCategoryId is { } subCategoryId ? envelopes.Where(s => s.Id == subCategoryId) : envelopes;
        envelopes = input.CategoryId is { } categoryId ? envelopes.Where(s => s.CategoryId == categoryId) : envelopes;
        envelopes = type is { } wanted ? envelopes.Where(s => s.Type == wanted) : envelopes;
        var allocations = db.Allocations.Where(a => a.BudgetId == input.BudgetId && a.Year == input.Year && (input.Month == null || a.Month == input.Month));

        var rows = await (
                from a in allocations
                join s in envelopes on a.SubCategoryId equals s.Id
                select new Tree(a.Id, a.Description, a.Amount, a.Month, a.Year, s.Id, s.Description, s.Type, s.SortOrder, s.CategoryId, s.Category.Description, s.Category.SortOrder, a.RowVersion))
            .AsNoTracking().ToListAsync(cancellationToken);
        if (input.IncludeEmpty)
        {
            rows.AddRange(await envelopes.Where(s => !s.IsArchived && !allocations.Any(a => a.SubCategoryId == s.Id))
                .Select(s => new Tree(null, null, 0, input.Month!.Value, input.Year!.Value, s.Id, s.Description, s.Type, s.SortOrder, s.CategoryId, s.Category.Description, s.Category.SortOrder, null))
                .ToListAsync(cancellationToken));
        }

        var ordered = rows
            .OrderBy(r => r.Year).ThenBy(r => r.Month).ThenBy(r => r.CategoryOrder).ThenBy(r => r.Category, StringComparer.CurrentCulture)
            .ThenBy(r => r.SubCategoryOrder).ThenBy(r => r.SubCategory, StringComparer.CurrentCulture)
            .Select(r => r.ToRow()).ToList();
        return input.Month is { } month ? await WithTotals(input.BudgetId, new YearMonth(input.Year!.Value, month), ordered, cancellationToken) : new AllocationList("USD", ordered, null, null, null);
    }

    private async Task<AllocationList> WithTotals(int budgetId, YearMonth month, List<AllocationRow> rows, CancellationToken cancellationToken)
    {
        var allocated = await db.Allocations.Where(a => a.BudgetId == budgetId && a.Year == month.Year && a.Month == month.Month).SumAsync(a => a.Amount, cancellationToken);
        var monthBudget = await db.MonthBudgets.Where(m => m.BudgetId == budgetId && m.Year == month.Year && m.Month == month.Month)
            .Select(m => m.Amount).SingleOrDefaultAsync(cancellationToken);
        return new AllocationList("USD", rows, allocated, monthBudget, monthBudget - allocated);
    }

    private sealed record Tree(
        int? Id,
        string? Description,
        decimal Amount,
        int Month,
        int Year,
        int SubCategoryId,
        string SubCategory,
        SubCategoryType Type,
        int SubCategoryOrder,
        int CategoryId,
        string Category,
        int CategoryOrder,
        ulong? RowVersion)
    {
        public AllocationRow ToRow() => new(
            Id, Description, Amount, Month, Year, Allocation.TypeOf(Type), SubCategoryId, SubCategory, Type, CategoryId, Category,
            RowVersion is { } version ? RowVersions.Format(version) : null);
    }
}
