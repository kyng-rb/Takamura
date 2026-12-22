using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Features.Users;

namespace Takamura.Application.Features.History;

public enum AuditAction
{
    Created,
    Updated,
    Deleted,
}

/// <summary>
/// One written row (UC-041, NFR-DATA-10): who did what to it and when. Append-only, so not an EntityBase: no soft delete, no version.
/// <see cref="Changes"/> is JSON: <c>{ field: [old, new] }</c> for an update, the whole row for a create or a delete.
/// <see cref="BudgetId"/> is null for rows that belong to every budget (exchange rates, DEC-017); those show to every signed-in member.
/// </summary>
public sealed class AuditEntry
{
    internal AuditEntry(int? budgetId, string entity, int entityId, AuditAction action, int? userId, DateTime at, string changes)
    {
        BudgetId = budgetId;
        Entity = entity;
        EntityId = entityId;
        Action = action;
        UserId = userId;
        At = at;
        Changes = changes;
    }

    public long Id { get; private set; }

    public int? BudgetId { get; private set; }

    public Budget? Budget { get; private set; }

    public string Entity { get; private set; }

    public int EntityId { get; private set; }

    public AuditAction Action { get; private set; }

    public int? UserId { get; private set; }

    public DateTime At { get; private set; }

    public string Changes { get; private set; }
}

public sealed class AuditEntryConfiguration : IEntityTypeConfiguration<AuditEntry>
{
    public void Configure(EntityTypeBuilder<AuditEntry> builder)
    {
        builder.ToTable("AuditEntries");
        builder.Property(a => a.Entity).HasMaxLength(30).IsUnicode(false);
        builder.Property(a => a.Changes).HasColumnType("nvarchar(max)").Metadata.SetMaxLength(null);
        builder.HasOne(a => a.Budget).WithMany().HasForeignKey(a => a.BudgetId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(a => a.UserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(a => new { a.BudgetId, a.Id });
        builder.HasIndex(a => new { a.BudgetId, a.Entity, a.EntityId });
    }
}
