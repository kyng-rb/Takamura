using FluentResults;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.Categories.RetrieveTree;

public sealed record RetrieveCategoryTreeInput(int BudgetId, bool IncludeArchived, string? Type);

/// <summary>UC-010: the budget's tree, for any member.</summary>
public sealed class RetrieveCategoryTreeService(TakamuraDbContext db, BudgetAccess access)
{
    public async Task<Result<IReadOnlyList<CategoryNode>>> Handle(RetrieveCategoryTreeInput input, CancellationToken cancellationToken)
    {
        var type = input.Type is null ? Result.Ok<SubCategoryType?>(null) : SubCategoryTypes.ParseRequired(input.Type).Map(t => (SubCategoryType?)t);
        if (type.IsFailed)
        {
            return type.ToResult();
        }

        var allowed = await access.CanRead(input.BudgetId, cancellationToken);
        if (allowed.IsFailed)
        {
            return allowed;
        }

        var categories = await db.Categories.AsNoTracking()
            .Where(c => c.BudgetId == input.BudgetId)
            .OrderBy(c => c.SortOrder).ThenBy(c => c.Description)
            .Select(c => new
            {
                c.Id,
                c.Description,
                c.Icon,
                c.SortOrder,
                c.RowVersion,
                SubCategories = c.SubCategories.OrderBy(s => s.SortOrder).ThenBy(s => s.Description)
                    .Select(s => new { s.Id, s.Description, s.Type, s.Icon, s.SortOrder, s.IsArchived, s.RowVersion })
                    .ToList(),
            })
            .ToListAsync(cancellationToken);

        return categories
            .Select(c => new CategoryNode(
                c.Id,
                c.Description,
                c.Icon,
                c.SortOrder,
                c.SubCategories.All(s => s.IsArchived),
                RowVersions.Format(c.RowVersion),
                [.. c.SubCategories
                    .Where(s => (input.IncludeArchived || !s.IsArchived) && (type.Value is null || s.Type == type.Value))
                    .Select(s => new SubCategoryNode(s.Id, s.Description, s.Type, s.Icon, s.SortOrder, s.IsArchived, RowVersions.Format(s.RowVersion)))]))
            .Where(c => (input.IncludeArchived || !c.Archived) && (type.Value is null || c.SubCategories.Count > 0))
            .ToList();
    }
}
