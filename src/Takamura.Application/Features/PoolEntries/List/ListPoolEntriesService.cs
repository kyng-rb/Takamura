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
        var direction = Direction(input.Direction);
        var errors = direction.Errors.Select(e => e.Message).Concat(Filters.DateRange(input.From, input.To)).Concat(Filters.Page(input.Page, input.PageSize)).ToList();
        return await access.Read(input.BudgetId, errors, async () => Result.Ok(await Read(input, Matching(input, direction.ValueOrDefault), cancellationToken)), cancellationToken);
    }

    /// <summary>"in" keeps money in (+), "out" money out (−); none keeps both.</summary>
    private static Result<int> Direction(string? direction) => direction?.Trim().ToUpperInvariant() switch
    {
        null => 0,
        "IN" => 1,
        "OUT" => -1,
        _ => Result.Fail("Direction must be one of: in, out"),
    };

    private IQueryable<PoolEntry> Matching(ListPoolEntriesInput input, int sign) => db.PoolEntries.AsNoTracking()
        .Where(e => e.BudgetId == input.BudgetId)
        .WhereIf(input.From is not null, e => e.Date >= input.From)
        .WhereIf(input.To is not null, e => e.Date <= input.To)
        .WhereIf(sign > 0, e => e.Amount > 0)
        .WhereIf(sign < 0, e => e.Amount < 0);

    private async Task<PoolEntryList> Read(ListPoolEntriesInput input, IQueryable<PoolEntry> entries, CancellationToken cancellationToken)
    {
        var count = await entries.CountAsync(cancellationToken);
        var totalIn = await entries.Where(e => e.Amount > 0).SumAsync(e => e.Amount, cancellationToken);
        var totalOut = -await entries.Where(e => e.Amount < 0).SumAsync(e => e.Amount, cancellationToken);
        var page = await (
                from e in entries.OrderByDescending(e => e.Date).ThenByDescending(e => e.Id).Skip((input.Page - 1) * input.PageSize).Take(input.PageSize)
                join u in db.Users on e.CreatedByUserId equals u.Id into authors
                from u in authors.DefaultIfEmpty()
                select new { e.Id, e.Date, e.Description, e.Amount, e.RowVersion, AuthorId = (int?)u.Id, AuthorName = u.DisplayName })
            .ToListAsync(cancellationToken);
        var items = page.Select(e => new PoolEntryItem(
            e.Id, e.Date, e.Description, e.Amount, e.AuthorId is { } id ? new Author(id, e.AuthorName) : null, RowVersions.Format(e.RowVersion))).ToList();
        return new PoolEntryList("USD", items, input.Page, input.PageSize, count, totalIn, totalOut);
    }
}
