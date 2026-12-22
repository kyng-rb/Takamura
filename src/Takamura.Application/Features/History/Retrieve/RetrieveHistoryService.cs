using System.Text.Json;
using FluentResults;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.History.Retrieve;

public sealed record RetrieveHistoryInput(
    int BudgetId, string? Entity = null, int? EntityId = null, DateOnly? From = null, DateOnly? To = null, int? UserId = null, int Page = 1, int PageSize = 50);

/// <summary>Who made a change; an account that no longer exists shows as "Deleted user" (NFR-PRIV-02).</summary>
public sealed record HistoryUser(int UserId, string DisplayName);

public sealed record HistoryItem(DateTime At, HistoryUser? User, string Entity, int EntityId, AuditAction Action, JsonElement Changes);

public sealed record HistoryPage(IReadOnlyList<HistoryItem> Items, int Page, int PageSize, int TotalCount);

/// <summary>UC-041: a budget's changes, newest first, for any member; universal rows (exchange rates) show in every budget.</summary>
public sealed class RetrieveHistoryService(TakamuraDbContext db, BudgetAccess access)
{
    public const string DeletedUser = "Deleted user";

    public async Task<Result<HistoryPage>> Handle(RetrieveHistoryInput input, CancellationToken cancellationToken)
    {
        var entity = Entity(input);
        var errors = entity.Errors.Select(e => e.Message).Concat(Filters.DateRange(input.From, input.To)).Concat(Filters.Page(input.Page, input.PageSize)).ToList();
        return await access.Read(input.BudgetId, errors, async () => Result.Ok(await Read(input, entity.ValueOrDefault, cancellationToken)), cancellationToken);
    }

    private static Result<string?> Entity(RetrieveHistoryInput input)
    {
        if (input.Entity is null)
        {
            return input.EntityId is null ? Result.Ok<string?>(null) : Result.Fail("Entity is required when entity id is given");
        }

        var name = AuditTrail.Entities.FirstOrDefault(n => string.Equals(n, input.Entity.Trim(), StringComparison.OrdinalIgnoreCase));
        return name is null ? Result.Fail($"Entity must be one of: {string.Join(", ", AuditTrail.Entities)}") : name;
    }

    private async Task<HistoryPage> Read(RetrieveHistoryInput input, string? entity, CancellationToken cancellationToken)
    {
        var entries = Matching(input, entity);
        var count = await entries.CountAsync(cancellationToken);
        var page = await entries.OrderByDescending(a => a.Id).Skip((input.Page - 1) * input.PageSize).Take(input.PageSize).ToListAsync(cancellationToken);
        var users = await Users(page, cancellationToken);
        var items = page.Select(a => new HistoryItem(
            a.At, a.UserId is { } id ? users[id] : null, a.Entity, a.EntityId, a.Action, JsonElement.Parse(a.Changes))).ToList();
        return new HistoryPage(items, input.Page, input.PageSize, count);
    }

    // From and to are days in GMT-6 (C5); At is UTC.
    private IQueryable<AuditEntry> Matching(RetrieveHistoryInput input, string? entity)
    {
        var start = input.From?.ToDateTime(TimeOnly.MinValue) - Calendar.Offset;
        var end = input.To?.AddDays(1).ToDateTime(TimeOnly.MinValue) - Calendar.Offset;
        return db.AuditEntries.AsNoTracking()
            .Where(a => a.BudgetId == input.BudgetId || a.BudgetId == null)
            .WhereIf(entity is not null, a => a.Entity == entity)
            .WhereIf(input.EntityId is not null, a => a.EntityId == input.EntityId)
            .WhereIf(input.UserId is not null, a => a.UserId == input.UserId)
            .WhereIf(start is not null, a => a.At >= start)
            .WhereIf(end is not null, a => a.At < end);
    }

    private async Task<Dictionary<int, HistoryUser>> Users(List<AuditEntry> page, CancellationToken cancellationToken)
    {
        var ids = page.Select(a => a.UserId).OfType<int>().Distinct().ToList();
        var users = await db.Users.IgnoreQueryFilters([TakamuraDbContext.SoftDeleteFilter]).Where(u => ids.Contains(u.Id))
            .Select(u => new { u.Id, u.DisplayName, u.Status }).ToListAsync(cancellationToken);
        return users.ToDictionary(u => u.Id, u => new HistoryUser(u.Id, u.Status == EntityStatus.Deleted ? DeletedUser : u.DisplayName));
    }
}
