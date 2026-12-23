using FluentResults;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Features.Balances;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.Categories.Change;

/// <summary>Absent or null keeps the value; a blank <see cref="Icon"/> takes it away. <see cref="Archived"/> on a category is a shortcut for all its subcategories (UC-011 A2, A3).</summary>
public sealed record ChangeCategoryInput(int CategoryId, string? Description, int? SortOrder, bool? Archived, string? IfMatch, string? Icon = null);

/// <summary>UC-011: rename, reorder, archive or unarchive a category. None of it changes a balance.</summary>
public sealed class ChangeCategoryService(TakamuraDbContext db, BudgetAccess access, BalanceCalculator balances, TimeProvider time)
{
    public async Task<Result<CategoryNode>> Handle(ChangeCategoryInput input, CancellationToken cancellationToken)
    {
        var errors = CategoryRules.Validate(input.Description, input.SortOrder, input.Icon);
        if (errors.Count > 0)
        {
            return Result.Fail(errors);
        }

        var category = await access.WriteRow<Category>(input.CategoryId, CategoryRules.Category, input.IfMatch, category => Apply(category, input, cancellationToken), cancellationToken);
        return category.Map(CategoryNode.From);
    }

    private async Task<Result> Apply(Category category, ChangeCategoryInput input, CancellationToken cancellationToken)
    {
        await db.Entry(category).Collection(c => c.SubCategories).LoadAsync(cancellationToken);
        var renamed = await Rename(category, input.Description?.Trim(), cancellationToken);
        if (renamed.IsFailed)
        {
            return renamed;
        }

        category.Picture(CategoryRules.Icon(category.Icon, input.Icon));
        if (input.SortOrder is { } position)
        {
            SortOrders.Place(await CategoryRules.Siblings(db, category, cancellationToken), category, position, (c, order) => c.Order(order));
        }

        return await Mark(category, input.Archived, cancellationToken);
    }

    private async Task<Result> Mark(Category category, bool? archived, CancellationToken cancellationToken) => archived switch
    {
        true => await Archive(category, cancellationToken),
        false => Unarchive(category),
        null => Result.Ok(),
    };

    private async Task<Result> Rename(Category category, string? description, CancellationToken cancellationToken)
    {
        if (description is null)
        {
            return Result.Ok();
        }

        var twin = await db.Categories.AnyAsync(c => c.BudgetId == category.BudgetId && c.Id != category.Id && c.Description == description, cancellationToken);
        category.Rename(description);
        return twin ? Result.Fail(CategoryRules.CategoryTwin) : Result.Ok();
    }

    private async Task<Result> Archive(Category category, CancellationToken cancellationToken)
    {
        var active = category.SubCategories.Where(s => !s.IsArchived).ToList();
        var allowed = await CategoryRules.CanArchive(db, balances, category.BudgetId, active, Calendar.ThisMonth(time), cancellationToken);
        active.ForEach(s => s.Archive());
        return allowed;
    }

    private static Result Unarchive(Category category)
    {
        foreach (var subCategory in category.SubCategories)
        {
            subCategory.Unarchive();
        }

        return Result.Ok();
    }
}
