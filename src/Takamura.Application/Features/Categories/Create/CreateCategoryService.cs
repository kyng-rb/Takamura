using FluentResults;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.Categories.Create;

public sealed record NewSubCategory(string? Description, string? Type);

public sealed record CreateCategoryInput(int BudgetId, string? Description, IReadOnlyList<NewSubCategory>? SubCategories);

public sealed record CreateCategoryOutput(int Id, string RowVersion, IReadOnlyList<SubCategorySummary> SubCategories) : IVersioned;

/// <summary>UC-009: a category with its subcategories, last in the budget's tree.</summary>
public sealed class CreateCategoryService(TakamuraDbContext db, BudgetAccess access)
{
    public const int MaxSubCategories = 50;

    public async Task<Result<CreateCategoryOutput>> Handle(CreateCategoryInput input, CancellationToken cancellationToken)
    {
        var valid = Text.Required(input.Description, "Description")
            .Bind(description => SubCategories(input.SubCategories ?? []).Map(subCategories => (description, subCategories)));
        if (valid.IsFailed)
        {
            return valid.ToResult();
        }

        var allowed = await access.CanWrite(input.BudgetId, cancellationToken);
        return allowed.IsFailed ? allowed : await Create(input.BudgetId, valid.Value.description, valid.Value.subCategories, cancellationToken);
    }

    private async Task<Result<CreateCategoryOutput>> Create(
        int budgetId, string description, List<(string, SubCategoryType)> subCategories, CancellationToken cancellationToken)
    {
        var last = await db.Categories.Where(c => c.BudgetId == budgetId).MaxAsync(c => (int?)c.SortOrder, cancellationToken) ?? 0;
        var category = Category.Create(budgetId, description, last + 1, subCategories);
        db.Categories.Add(category);
        if (!await db.TrySaveUnique(cancellationToken))
        {
            return Result.Fail("A category with this description already exists");
        }

        return new CreateCategoryOutput(
            category.Id, RowVersions.Format(category.RowVersion), [.. category.SubCategories.OrderBy(s => s.SortOrder).Select(SubCategorySummary.From)]);
    }

    private static Result<List<(string, SubCategoryType)>> SubCategories(IReadOnlyList<NewSubCategory> requested)
    {
        if (requested.Count == 0)
        {
            return Result.Fail("A category needs at least 1 subcategory");
        }

        if (requested.Count > MaxSubCategories)
        {
            return Result.Fail($"A category can have at most {MaxSubCategories} subcategories in one request");
        }

        var parsed = requested.Select(Parse).ToList();
        var invalid = parsed.FirstOrDefault(p => p.IsFailed);
        if (invalid is not null)
        {
            return invalid.ToResult();
        }

        var subCategories = parsed.Select(p => p.Value).ToList();
        return subCategories.DistinctBy(s => s.Item1, StringComparer.OrdinalIgnoreCase).Count() == subCategories.Count
            ? subCategories
            : Result.Fail("SubCategory descriptions must be unique");
    }

    private static Result<(string, SubCategoryType)> Parse(NewSubCategory subCategory) =>
        Text.Required(subCategory.Description, "SubCategory description")
            .Bind(description => SubCategoryTypes.Parse(subCategory.Type).Map(type => (description, type)));
}
