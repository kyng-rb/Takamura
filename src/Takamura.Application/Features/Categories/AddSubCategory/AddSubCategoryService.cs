using FluentResults;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.Categories.AddSubCategory;

public sealed record AddSubCategoryInput(int CategoryId, string? Description, string? Type, string? Icon = null);

/// <summary>UC-009: one more subcategory, last in its category. A category whose subcategories were all archived becomes active again.</summary>
public sealed class AddSubCategoryService(TakamuraDbContext db, BudgetAccess access)
{
    private const string Duplicate = "This category already has a subcategory with this description";

    public async Task<Result<SubCategorySummary>> Handle(AddSubCategoryInput input, CancellationToken cancellationToken)
    {
        var valid = Text.Required(input.Description, "Description")
            .Bind(description => SubCategoryTypes.Parse(input.Type)
                .Bind(type => Icons.Parse(input.Icon).Map(icon => new NewEnvelope(description, type, icon))));
        if (valid.IsFailed)
        {
            return valid.ToResult();
        }

        var allowed = await CanWrite(input.CategoryId, cancellationToken);
        if (allowed.IsFailed)
        {
            return allowed;
        }

        var unique = await IsNew(input.CategoryId, valid.Value.Description, cancellationToken);
        return unique.IsFailed ? unique : await Add(input.CategoryId, valid.Value, cancellationToken);
    }

    private async Task<Result> CanWrite(int categoryId, CancellationToken cancellationToken)
    {
        var category = await db.Categories.Where(c => c.Id == categoryId).Select(c => new { c.BudgetId }).SingleOrDefaultAsync(cancellationToken);
        return category is null
            ? Result.Fail(new NotFoundError("Category does not exist"))
            : await access.CanWrite(category.BudgetId, cancellationToken);
    }

    private async Task<Result> IsNew(int categoryId, string description, CancellationToken cancellationToken)
    {
        var twin = await db.SubCategories
            .Where(s => s.CategoryId == categoryId && s.Description == description)
            .Select(s => new { s.Description, s.IsArchived })
            .SingleOrDefaultAsync(cancellationToken);
        if (twin is null)
        {
            return Result.Ok();
        }

        return Result.Fail(twin.IsArchived ? $"This category already has an archived subcategory {twin.Description}; unarchive it instead" : Duplicate);
    }

    // The unique index still answers when another request adds the same description first.
    private async Task<Result<SubCategorySummary>> Add(int categoryId, NewEnvelope envelope, CancellationToken cancellationToken)
    {
        var last = await db.SubCategories.Where(s => s.CategoryId == categoryId).MaxAsync(s => (int?)s.SortOrder, cancellationToken) ?? 0;
        var subCategory = SubCategory.Create(categoryId, envelope, last + 1);
        db.SubCategories.Add(subCategory);
        return await db.TrySaveUnique(cancellationToken) ? SubCategorySummary.From(subCategory) : Result.Fail(Duplicate);
    }
}
