using Microsoft.EntityFrameworkCore;
using Takamura.Application.Features.Categories;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.Balances;

/// <summary>An envelope with what a report shows of it and where it sits in the tree.</summary>
public sealed record EnvelopeNode(int Id, string Name, SubCategoryType Type, bool IsArchived, int Order, int CategoryId, string Category, int CategoryOrder);

/// <summary>Every envelope of a budget in the tree order of UC-010, archived ones included: reports decide which to show.</summary>
internal static class EnvelopeTree
{
    public static async Task<List<EnvelopeNode>> Load(TakamuraDbContext db, int budgetId, CancellationToken cancellationToken)
    {
        var tree = await db.SubCategories.AsNoTracking()
            .Where(s => s.Category.BudgetId == budgetId)
            .Select(s => new EnvelopeNode(s.Id, s.Description, s.Type, s.IsArchived, s.SortOrder, s.CategoryId, s.Category.Description, s.Category.SortOrder))
            .ToListAsync(cancellationToken);
        return [.. tree.OrderBy(e => e.CategoryOrder).ThenBy(e => e.Category, StringComparer.CurrentCulture).ThenBy(e => e.Order).ThenBy(e => e.Name, StringComparer.CurrentCulture)];
    }

    /// <summary>The envelopes grouped by category, keeping the tree order.</summary>
    public static IEnumerable<IGrouping<(int CategoryId, string Category), T>> ByCategory<T>(IEnumerable<(EnvelopeNode Envelope, T Row)> rows) =>
        rows.GroupBy(r => (r.Envelope.CategoryId, r.Envelope.Category), r => r.Row);
}
