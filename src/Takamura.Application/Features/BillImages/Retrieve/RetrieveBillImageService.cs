using FluentResults;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.BillImages.Retrieve;

public sealed record RetrieveBillImageInput(int ImageId);

public sealed record BillImageFile(byte[] Content, string ContentType);

/// <summary>UC-045: the picture itself, for any member of its budget (C1).</summary>
public sealed class RetrieveBillImageService(TakamuraDbContext db, BillImageStore store)
{
    public async Task<Result<BillImageFile>> Handle(RetrieveBillImageInput input, CancellationToken cancellationToken)
    {
        var image = await db.BillImages.AsNoTracking()
            .Where(i => i.Id == input.ImageId)
            .Select(i => new { i.BlobKey, i.ContentType })
            .SingleOrDefaultAsync(cancellationToken);
        return image is null
            ? Result.Fail(new NotFoundError(BillImageMessages.Row.Missing))
            : new BillImageFile(await store.Read(image.BlobKey, cancellationToken), image.ContentType);
    }
}
