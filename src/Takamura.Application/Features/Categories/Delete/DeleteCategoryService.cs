using FluentResults;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.Categories.Delete;

public sealed record DeleteCategoryInput(int CategoryId, string? IfMatch);

/// <summary>UC-011 A4: a category and all its subcategories, in one transaction (C9), only when no money row points at any of them.</summary>
public sealed class DeleteCategoryService(TakamuraDbContext db, BudgetAccess access)
{
    public async Task<Result> Handle(DeleteCategoryInput input, CancellationToken cancellationToken) =>
        (await access.WriteRow<Category>(input.CategoryId, CategoryRules.Category, input.IfMatch, async category =>
        {
            await db.Entry(category).Collection(c => c.SubCategories).LoadAsync(cancellationToken);
            var allowed = await CategoryRules.CanDelete(db, [.. category.SubCategories], cancellationToken);
            if (allowed.IsSuccess)
            {
                var siblings = await CategoryRules.Siblings(db, category, cancellationToken);
                SortOrders.Remove(siblings, category, (c, order) => c.Order(order));
                db.SubCategories.RemoveRange(category.SubCategories);
                db.Remove(category);
            }

            return allowed;
        }, cancellationToken)).ToResult();
}
