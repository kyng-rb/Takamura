using FluentResults;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.Categories.DeleteSubCategory;

public sealed record DeleteSubCategoryInput(int SubCategoryId, string? IfMatch);

/// <summary>UC-011 A4: an envelope no money row points at; otherwise it is archived instead.</summary>
public sealed class DeleteSubCategoryService(TakamuraDbContext db, BudgetAccess access)
{
    public async Task<Result> Handle(DeleteSubCategoryInput input, CancellationToken cancellationToken) =>
        (await access.WriteRow<SubCategory>(input.SubCategoryId, CategoryRules.BudgetOf(db, input.SubCategoryId), CategoryRules.SubCategory, input.IfMatch, async subCategory =>
        {
            var allowed = await CategoryRules.CanDelete(db, [subCategory], cancellationToken);
            if (allowed.IsSuccess)
            {
                var siblings = await CategoryRules.Siblings(db, subCategory.CategoryId, cancellationToken);
                SortOrders.Remove(siblings, subCategory, (s, order) => s.Order(order));
                db.Remove(subCategory);
            }

            return allowed;
        }, cancellationToken)).ToResult();
}
