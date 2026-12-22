using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Takamura.Application.Common;
using Takamura.Application.Features.Allocations;
using Takamura.Application.Features.Bills;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Features.Categories;
using Takamura.Application.Features.ExchangeRates;
using Takamura.Application.Features.Invitations;
using Takamura.Application.Features.Months;
using Takamura.Application.Features.PoolEntries;
using Takamura.Application.Features.SinkingFunds;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.History;

/// <summary>
/// What a save is about to write, captured before it (UC-041): the values a save replaces are gone after it. The entries are made
/// after it, once new rows have their ids. Users and bill lines have no history of their own: a bill's entry carries its lines.
/// </summary>
internal sealed class AuditTrail
{
    /// <summary>The names <c>?entity=</c> accepts; ScheduledBill comes with its feature (UC-030).</summary>
    public static readonly string[] Entities =
        ["Allocation", "MonthBudget", "PoolEntry", "Bill", "Category", "SubCategory", "SinkingFundTarget", "ScheduledBill", "Member", "Invitation", "Budget", "ExchangeRate"];

    private static readonly Dictionary<Type, string> Names = new()
    {
        [typeof(Allocation)] = "Allocation",
        [typeof(MonthBudget)] = "MonthBudget",
        [typeof(PoolEntry)] = "PoolEntry",
        [typeof(Bill)] = "Bill",
        [typeof(Category)] = "Category",
        [typeof(SubCategory)] = "SubCategory",
        [typeof(SinkingFundTarget)] = "SinkingFundTarget",
        [typeof(BudgetMember)] = "Member",
        [typeof(BudgetInvitation)] = "Invitation",
        [typeof(Budget)] = "Budget",
        [typeof(ExchangeRate)] = "ExchangeRate",
    };

    // Bookkeeping every row has (C6, C7, C10): the entry itself says who, when and what happened.
    private static readonly HashSet<string> Skipped =
    [
        nameof(EntityBase.Id), nameof(EntityBase.Status), nameof(EntityBase.CreatedAt), nameof(EntityBase.LastUpdateAt),
        nameof(EntityBase.CreatedByUserId), nameof(EntityBase.LastUpdatedByUserId), nameof(EntityBase.RowVersion), nameof(BillLine.BillId),
    ];

    private static readonly JsonSerializerOptions Json = new() { Converters = { new JsonStringEnumConverter() } };

    private readonly List<Pending> _pending;

    private AuditTrail(List<Pending> pending) => _pending = pending;

    public bool IsEmpty => _pending.Count == 0;

    /// <summary>Call after the bookkeeping is stamped and before saving.</summary>
    public static AuditTrail Capture(ChangeTracker tracker)
    {
        var pending = tracker.Entries<EntityBase>()
            .Where(e => e.State is EntityState.Added or EntityState.Modified && Names.ContainsKey(e.Metadata.ClrType))
            .Select(e => Snapshot(tracker, e))
            .ToList();
        return new AuditTrail(pending);
    }

    /// <summary>The entries, once the save gave new rows their ids.</summary>
    public async Task<List<AuditEntry>> Entries(TakamuraDbContext db, int? userId, DateTime at, CancellationToken cancellationToken)
    {
        var entries = new List<AuditEntry>();
        foreach (var pending in _pending)
        {
            var changes = pending.Changes ?? Row(pending.Entry.CurrentValues, pending.Lines);
            var budgetId = await BudgetOf(db, pending.Entry.Entity, cancellationToken);
            entries.Add(new AuditEntry(budgetId, Names[pending.Entry.Metadata.ClrType], pending.Entry.Entity.Id, pending.Action, userId, at, JsonSerializer.Serialize(changes, Json)));
        }

        return entries;
    }

    /// <summary>A bill whose lines changed is a changed bill: its version, authorship and history move with them (UC-026).</summary>
    public static void TouchBillsOfChangedLines(ChangeTracker tracker)
    {
        var bills = tracker.Entries<BillLine>().Where(l => l.State is EntityState.Added or EntityState.Deleted or EntityState.Modified)
            .Select(l => l.Entity.Bill).Where(b => b is not null).Distinct().ToList();
        foreach (var bill in bills.Select(tracker.Context.Entry).Where(b => b.State == EntityState.Unchanged))
        {
            bill.State = EntityState.Modified;
        }
    }

    private static Pending Snapshot(ChangeTracker tracker, EntityEntry<EntityBase> entry)
    {
        var lines = entry.Entity is Bill bill ? Lines(tracker, bill) : null;
        if (entry.State == EntityState.Added)
        {
            return new Pending(entry, AuditAction.Created, null, lines);
        }

        return entry.Entity.Status == EntityStatus.Deleted
            ? new Pending(entry, AuditAction.Deleted, Row(entry.OriginalValues, lines), lines)
            : new Pending(entry, AuditAction.Updated, Diff(entry, lines), lines);
    }

    private static Dictionary<string, object?> Diff(EntityEntry entry, object?[]? lines)
    {
        var changes = Audited(entry.CurrentValues)
            .Where(p => !Equals(entry.OriginalValues[p], entry.CurrentValues[p]))
            .ToDictionary(p => Key(p.Name), p => (object?)new[] { entry.OriginalValues[p], entry.CurrentValues[p] });
        return WithLines(changes, lines);
    }

    private static Dictionary<string, object?> Row(PropertyValues values, object?[]? lines) =>
        WithLines(Audited(values).ToDictionary(p => Key(p.Name), p => values[p]), lines);

    private static Dictionary<string, object?> WithLines(Dictionary<string, object?> changes, object?[]? lines)
    {
        if (lines is not null)
        {
            changes["lines"] = lines;
        }

        return changes;
    }

    // [before, after]: the lines the bill had when read, and the ones it will have.
    private static object?[] Lines(ChangeTracker tracker, Bill bill)
    {
        var before = tracker.Entries<BillLine>()
            .Where(l => l.State != EntityState.Added && Equals(l.OriginalValues[nameof(BillLine.BillId)], bill.Id))
            .OrderBy(l => l.OriginalValues[nameof(BillLine.Position)])
            .Select(l => Row(l.OriginalValues, null));
        var after = bill.Lines.OrderBy(l => l.Position).Select(l => Row(tracker.Context.Entry(l).CurrentValues, null));
        return [before.ToList(), after.ToList()];
    }

    private static IEnumerable<Microsoft.EntityFrameworkCore.Metadata.IProperty> Audited(PropertyValues values) =>
        values.Properties.Where(p => !Skipped.Contains(p.Name) && p.ClrType != typeof(byte[]));

    private static string Key(string name) => JsonNamingPolicy.CamelCase.ConvertName(name);

    private static async Task<int?> BudgetOf(TakamuraDbContext db, EntityBase entity, CancellationToken cancellationToken) => entity switch
    {
        IBudgetRow row => row.BudgetId,
        Budget budget => budget.Id,
        SubCategory sub => sub.Category?.BudgetId
            ?? await db.Categories.IgnoreQueryFilters().Where(c => c.Id == sub.CategoryId).Select(c => (int?)c.BudgetId).SingleAsync(cancellationToken),
        _ => null,
    };

    private sealed record Pending(EntityEntry<EntityBase> Entry, AuditAction Action, Dictionary<string, object?>? Changes, object?[]? Lines);
}
