using FluentResults;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Features.Categories;
using Takamura.Application.Features.Users;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.Budgets.Create;

public sealed record CreateBudgetInput(string? Title, int? CopyCategoriesFromBudgetId = null, int? HealthyRangePercent = null);

public sealed record CreateBudgetOutput(int Id, string Title, BudgetRole Role, bool Archived, int HealthyRangePercent, string RowVersion) : IVersioned;

/// <summary>UC-013: a new budget owned by the caller, optionally with the active category tree of another of their budgets (A1).</summary>
public sealed class CreateBudgetService(TakamuraDbContext db, ICurrentUser currentUser)
{
    private const string Duplicate = "A budget with this title already exists";

    public async Task<Result<CreateBudgetOutput>> Handle(CreateBudgetInput input, CancellationToken cancellationToken)
    {
        var title = Text.Required(input.Title, "Title", Budget.MaxTitleLength);
        var valid = Result.Merge(title.ToResult(), Budget.ValidateHealthyRange(input.HealthyRangePercent));
        if (valid.IsFailed)
        {
            return valid;
        }

        var budget = Budget.Create(title.Value, currentUser.Id);
        budget.SetHealthyRange(input.HealthyRangePercent ?? Budget.DefaultHealthyRangePercent);
        db.Budgets.Add(budget);
        var copied = await CopyCategories(input.CopyCategoriesFromBudgetId, budget, cancellationToken);
        if (copied.IsFailed)
        {
            return copied;
        }

        return await db.TrySaveUnique(cancellationToken)
            ? new CreateBudgetOutput(budget.Id, budget.Title, BudgetRole.Owner, budget.IsArchived, budget.HealthyRangePercent, RowVersions.Format(budget.RowVersion))
            : Result.Fail(Duplicate);
    }

    // A1: active categories and subcategories with their types, icons and order; never money rows or targets. The source may be archived.
    private async Task<Result> CopyCategories(int? sourceId, Budget budget, CancellationToken cancellationToken)
    {
        if (sourceId is null)
        {
            return Result.Ok();
        }

        if (!await db.Budgets.AnyAsync(b => b.Id == sourceId, cancellationToken))
        {
            return Result.Fail("Budget to copy from does not exist");
        }

        var categories = await db.Categories.AsNoTracking()
            .Where(c => c.BudgetId == sourceId)
            .OrderBy(c => c.SortOrder)
            .Select(c => new
            {
                c.Description,
                c.Icon,
                c.SortOrder,
                SubCategories = c.SubCategories.Where(s => !s.IsArchived).OrderBy(s => s.SortOrder).Select(s => new NewEnvelope(s.Description, s.Type, s.Icon)).ToList(),
            })
            .ToListAsync(cancellationToken);
        foreach (var category in categories.Where(c => c.SubCategories.Count > 0))
        {
            db.Categories.Add(Category.Create(budget, category.Description, category.Icon, category.SortOrder, category.SubCategories));
        }

        return Result.Ok();
    }
}
