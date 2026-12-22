using FluentResults;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Features.Balances;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.Categories.ChangeSubCategory;

/// <summary>Absent or null keeps the value. <see cref="CategoryId"/> moves it to another category of the same budget (UC-011 A5).</summary>
public sealed record ChangeSubCategoryInput(int SubCategoryId, string? Description, int? SortOrder, string? Type, bool? Archived, int? CategoryId, string? IfMatch);

/// <summary>UC-011, UC-012: rename, reorder, classify, move, archive or unarchive an envelope. None of it changes a balance.</summary>
public sealed class ChangeSubCategoryService(TakamuraDbContext db, BudgetAccess access, BalanceCalculator balances, TimeProvider time)
{
    public async Task<Result<SubCategoryNode>> Handle(ChangeSubCategoryInput input, CancellationToken cancellationToken)
    {
        var type = input.Type is null ? Result.Ok<SubCategoryType?>(null) : SubCategoryTypes.ParseRequired(input.Type).Map(t => (SubCategoryType?)t);
        var errors = CategoryRules.Validate(input.Description, input.SortOrder).Concat(type.Errors.Select(e => e.Message)).ToList();
        if (errors.Count > 0)
        {
            return Result.Fail(errors);
        }

        var subCategory = await access.WriteRow<SubCategory>(
            input.SubCategoryId, CategoryRules.BudgetOf(db, input.SubCategoryId), CategoryRules.SubCategory, input.IfMatch,
            subCategory => Apply(subCategory, input, type.Value, cancellationToken), cancellationToken);
        return subCategory.Map(SubCategoryNode.From);
    }

    private async Task<Result> Apply(SubCategory subCategory, ChangeSubCategoryInput input, SubCategoryType? type, CancellationToken cancellationToken)
    {
        var budgetId = await db.Categories.Where(c => c.Id == subCategory.CategoryId).Select(c => c.BudgetId).SingleAsync(cancellationToken);
        var placed = await Place(subCategory, budgetId, input, cancellationToken);
        var named = placed.IsSuccess ? await Rename(subCategory, input.Description?.Trim(), cancellationToken) : placed;
        if (named.IsFailed)
        {
            return named;
        }

        if (type is { } newType)
        {
            subCategory.Classify(newType);
        }

        return input.Archived switch
        {
            true when !subCategory.IsArchived => await Archive(subCategory, budgetId, cancellationToken),
            false => Unarchive(subCategory),
            _ => Result.Ok(),
        };
    }

    // A move closes the gap it leaves and lands last in its new category unless a position was sent (A5, A6).
    private async Task<Result> Place(SubCategory subCategory, int budgetId, ChangeSubCategoryInput input, CancellationToken cancellationToken)
    {
        var target = input.CategoryId ?? subCategory.CategoryId;
        if (target != subCategory.CategoryId)
        {
            if (!await db.Categories.AnyAsync(c => c.Id == target && c.BudgetId == budgetId, cancellationToken))
            {
                return Result.Fail("Category does not exist");
            }

            SortOrders.Remove(await CategoryRules.Siblings(db, subCategory.CategoryId, cancellationToken), subCategory, (s, order) => s.Order(order));
            subCategory.MoveTo(target);
        }

        if (input.SortOrder is not null || input.CategoryId is not null)
        {
            SortOrders.Place(await CategoryRules.Siblings(db, target, cancellationToken), subCategory, input.SortOrder, (s, order) => s.Order(order));
        }

        return Result.Ok();
    }

    private async Task<Result> Rename(SubCategory subCategory, string? description, CancellationToken cancellationToken)
    {
        var name = description ?? subCategory.Description;
        var twin = await db.SubCategories.AnyAsync(s => s.CategoryId == subCategory.CategoryId && s.Id != subCategory.Id && s.Description == name, cancellationToken);
        subCategory.Rename(name);
        return twin ? Result.Fail(CategoryRules.SubCategoryTwin) : Result.Ok();
    }

    private async Task<Result> Archive(SubCategory subCategory, int budgetId, CancellationToken cancellationToken)
    {
        var allowed = await CategoryRules.CanArchive(db, balances, budgetId, [subCategory], Calendar.ThisMonth(time), cancellationToken);
        subCategory.Archive();
        return allowed;
    }

    private static Result Unarchive(SubCategory subCategory)
    {
        subCategory.Unarchive();
        return Result.Ok();
    }
}
