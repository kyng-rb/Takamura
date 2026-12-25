using FluentResults;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.BillImages.Delete;

public sealed record DeleteBillImageInput(int ImageId, string? IfMatch);

/// <summary>UC-045: takes an image off its bill, which frees its place. Its file stays until the cleanup (DEC-026).</summary>
public sealed class DeleteBillImageService(TakamuraDbContext db, BudgetAccess access)
{
    public async Task<Result> Handle(DeleteBillImageInput input, CancellationToken cancellationToken) =>
        (await access.WriteRow<BillImage>(input.ImageId, BillImageMessages.Row, input.IfMatch, image =>
        {
            db.Remove(image);
            return Task.FromResult(Result.Ok());
        }, cancellationToken)).ToResult();
}
