using FluentResults;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Features.Bills;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.BillImages.Create;

public sealed record CreateBillImageInput(int BillId, byte[]? Content);

/// <summary>
/// UC-045: adds an image to a bill. The file is stored first and its row after, so a failure can leave a file without a row
/// (the cleanup deletes it) but never a row without its file (DEC-026).
/// </summary>
public sealed class CreateBillImageService(TakamuraDbContext db, BudgetAccess access, BillImageStore store)
{
    public const int MaxSize = 5 * 1024 * 1024;

    public async Task<Result<BillImageSummary>> Handle(CreateBillImageInput input, CancellationToken cancellationToken)
    {
        var contentType = Validate(input.Content);
        if (contentType.IsFailed)
        {
            return contentType.ToResult();
        }

        var budgetId = await access.CanWriteRow<Bill>(input.BillId, BillMessages.Row.Missing, cancellationToken);
        if (budgetId.IsFailed)
        {
            return budgetId.ToResult();
        }

        // Random, so nothing about the bill or the person can be read from it.
        var key = Guid.NewGuid().ToString("N");
        await store.Save(key, input.Content!, cancellationToken);
        return await Add(position => BillImage.Create(budgetId.Value, input.BillId, position, key, contentType.Value, input.Content!.Length), budgetId.Value, input.BillId, cancellationToken);
    }

    private static Result<string> Validate(byte[]? content)
    {
        if (content is null or [])
        {
            return Result.Fail("Image is required");
        }

        if (content.Length > MaxSize)
        {
            return Result.Fail(new TooLargeError("Image must be at most 5 MB"));
        }

        return ImageTypes.Of(content) is { } type ? type : Result.Fail("Image must be a JPEG, PNG or WebP");
    }

    // As the budget's only writer, so two uploads at once can't both take the last place, and the bill can't be deleted meanwhile.
    private async Task<Result<BillImageSummary>> Add(Func<int, BillImage> create, int budgetId, int billId, CancellationToken cancellationToken)
    {
        await using var transaction = await db.BeginBudgetWrite(budgetId, cancellationToken);
        if (!await db.Bills.AnyAsync(b => b.Id == billId, cancellationToken))
        {
            return Result.Fail(new NotFoundError(BillMessages.Row.Missing));
        }

        var taken = await db.BillImages.Where(i => i.BillId == billId).Select(i => i.Position).ToListAsync(cancellationToken);
        var free = Enumerable.Range(1, BillImage.MaxPerBill).Except(taken).ToList();
        if (free.Count == 0)
        {
            return Result.Fail($"A bill can have at most {BillImage.MaxPerBill} images");
        }

        var image = create(free[0]);
        db.BillImages.Add(image);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new BillImageSummary(image.Id, image.Position, image.ContentType, image.Size, RowVersions.Format(image.RowVersion));
    }
}
