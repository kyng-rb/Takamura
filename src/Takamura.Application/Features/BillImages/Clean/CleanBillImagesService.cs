using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.BillImages.Clean;

/// <summary>
/// DEC-026: deletes the files nobody can need any more: those with no row a day after they were stored (an upload that failed
/// halfway), and those of images and bills deleted more than 30 days ago. Rows stay. Running it twice changes nothing.
/// </summary>
public sealed class CleanBillImagesService(TakamuraDbContext db, BillImageStore store, TimeProvider time)
{
    public static readonly TimeSpan Unclaimed = TimeSpan.FromDays(1);

    public static readonly TimeSpan Retention = TimeSpan.FromDays(30);

    /// <summary>Answers how many files were deleted.</summary>
    public async Task<int> Handle(CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var stored = await store.StoredBefore(now - Unclaimed, cancellationToken);
        var expired = stored.Except(await Needed((now - Retention).UtcDateTime, cancellationToken)).ToList();
        foreach (var key in expired)
        {
            await store.Delete(key, cancellationToken);
        }

        return expired.Count;
    }

    // Every budget's rows, deleted ones too: nobody is signed in here, and a deleted row says when it was deleted.
    private Task<List<string>> Needed(DateTime deletedSince, CancellationToken cancellationToken) =>
        db.BillImages.IgnoreQueryFilters().AsNoTracking()
            .Where(i => (i.Status != EntityStatus.Deleted || i.LastUpdateAt >= deletedSince)
                && (i.Bill.Status != EntityStatus.Deleted || i.Bill.LastUpdateAt >= deletedSince))
            .Select(i => i.BlobKey)
            .ToListAsync(cancellationToken);
}
