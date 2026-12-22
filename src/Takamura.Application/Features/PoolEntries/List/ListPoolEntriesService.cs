using FluentResults;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Features.Users;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.PoolEntries.List;

public sealed record ListPoolEntriesInput(int BudgetId, DateOnly? From = null, DateOnly? To = null, string? Direction = null, int Page = 1, int PageSize = 50);

public sealed record PoolEntryItem(int Id, DateOnly Date, string Description, decimal Amount, Author? CreatedBy, string RowVersion);

/// <summary>A page of entries; the totals cover every matching entry, not just the page (UC-017).</summary>
public sealed record PoolEntryList(
    string Currency, IReadOnlyList<PoolEntryItem> Items, int Page, int PageSize, int TotalCount, decimal TotalIn, decimal TotalOut);

/// <summary>UC-017: the budget's pool entries, newest first, for any member.</summary>
public sealed class ListPoolEntriesService(TakamuraDbContext db, BudgetAccess access)
{
    public async Task<Result<PoolEntryList>> Handle(ListPoolEntriesInput input, CancellationToken cancellationToken)
    {
        var errors = Filters.DateRange(input.From, input.To).Concat(Filters.Page(input.Page, input.PageSize)).ToList();
        var direction = input.Direction?.Trim().ToUpperInvariant();
        if (direction is not (null or "IN" or "OUT"))
        {
            errors.Insert(0, "Direction must be one of: in, out");
        }

        if (errors.Count > 0)
        {
            return Result.Fail(errors);
        }

        var allowed = await access.CanRead(input.BudgetId, cancellationToken);
        return allowed.IsFailed ? allowed : await Read(input, Matching(input, direction), cancellationToken);
    }

    private IQueryable<PoolEntry> Matching(ListPoolEntriesInput input, string? direction)
    {
        var entries = db.PoolEntries.AsNoTracking().Where(e => e.BudgetId == input.BudgetId);
        entries = input.From is { } from ? entries.Where(e => e.Date >= from) : entries;
        entries = input.To is { } to ? entries.Where(e => e.Date <= to) : entries;
        return direction switch
        {
            "IN" => entries.Where(e => e.Amount > 0),
            "OUT" => entries.Where(e => e.Amount < 0),
            _ => entries,
        };
    }

    private async Task<PoolEntryList> Read(ListPoolEntriesInput input, IQueryable<PoolEntry> entries, CancellationToken cancellationToken)
    {
        var totals = await entries.GroupBy(_ => 1)
            .Select(g => new { Count = g.Count(), In = g.Sum(e => e.Amount > 0 ? e.Amount : 0), Out = g.Sum(e => e.Amount < 0 ? -e.Amount : 0) })
            .SingleOrDefaultAsync(cancellationToken);
        var page = await (
                from e in entries.OrderByDescending(e => e.Date).ThenByDescending(e => e.Id).Skip((input.Page - 1) * input.PageSize).Take(input.PageSize)
                join u in db.Users on e.CreatedByUserId equals u.Id into authors
                from u in authors.DefaultIfEmpty()
                select new { e.Id, e.Date, e.Description, e.Amount, e.RowVersion, AuthorId = (int?)u.Id, AuthorName = u.DisplayName })
            .ToListAsync(cancellationToken);
        var items = page.Select(e => new PoolEntryItem(
            e.Id, e.Date, e.Description, e.Amount, e.AuthorId is { } id ? new Author(id, e.AuthorName) : null, RowVersions.Format(e.RowVersion))).ToList();
        return new PoolEntryList("USD", items, input.Page, input.PageSize, totals?.Count ?? 0, totals?.In ?? 0, totals?.Out ?? 0);
    }
}
