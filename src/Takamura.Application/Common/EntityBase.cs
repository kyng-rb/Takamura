namespace Takamura.Application.Common;

public enum EntityStatus
{
    Created,
    Updated,
    Deleted,
}

/// <summary>
/// What every entity has (catalog §7): soft delete (C6), authorship (C7) and concurrency (C10).
/// The DbContext fills these on save; nothing else writes them.
/// </summary>
public abstract class EntityBase
{
    public int Id { get; private set; }

    public EntityStatus Status { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public DateTime LastUpdateAt { get; private set; }

    /// <summary>Null when nobody was signed in: a user's own row is created by their first sign-in (UC-001).</summary>
    public int? CreatedByUserId { get; private set; }

    public int? LastUpdatedByUserId { get; private set; }

    public ulong RowVersion { get; private set; }

    internal void MarkCreated(DateTime now, int? userId)
    {
        Status = EntityStatus.Created;
        CreatedAt = now;
        CreatedByUserId = userId;
        MarkChanged(now, userId);
    }

    internal void MarkUpdated(DateTime now, int? userId)
    {
        Status = EntityStatus.Updated;
        MarkChanged(now, userId);
    }

    internal void MarkDeleted(DateTime now, int? userId)
    {
        Status = EntityStatus.Deleted;
        MarkChanged(now, userId);
    }

    private void MarkChanged(DateTime now, int? userId)
    {
        LastUpdateAt = now;
        LastUpdatedByUserId = userId;
    }
}
