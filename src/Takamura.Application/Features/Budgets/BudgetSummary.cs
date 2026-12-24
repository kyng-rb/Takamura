using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;

namespace Takamura.Application.Features.Budgets;

/// <summary>A budget as its members see it (UC-014): the list and the GET by id share this shape.</summary>
public sealed record BudgetSummary(int Id, string Title, BudgetRole Role, string OwnerDisplayName, bool Archived, int HealthyRangePercent, string RowVersion)
    : IVersioned;

internal static class BudgetSummaries
{
    /// <summary>Reads <paramref name="budgets"/> as <paramref name="userId"/> sees them, ordered by title ignoring case.</summary>
    public static async Task<List<BudgetSummary>> Read(IQueryable<Budget> budgets, int userId, CancellationToken cancellationToken)
    {
        var rows = await budgets.AsNoTracking()
            .OrderBy(b => b.Title)
            .ThenBy(b => b.Id)
            .Select(b => new
            {
                b.Id,
                b.Title,
                Role = b.Members.Where(m => m.UserId == userId).Select(m => m.Role).First(),
                OwnerDisplayName = b.Owner.DisplayName,
                b.IsArchived,
                b.HealthyRangePercent,
                b.RowVersion,
            })
            .ToListAsync(cancellationToken);
        return [.. rows.Select(r => new BudgetSummary(r.Id, r.Title, r.Role, r.OwnerDisplayName, r.IsArchived, r.HealthyRangePercent, RowVersions.Format(r.RowVersion)))];
    }
}
