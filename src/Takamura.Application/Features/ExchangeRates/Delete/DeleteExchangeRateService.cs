using FluentResults;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Takamura.Application.Common;
using Takamura.Application.Features.Users;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.ExchangeRates.Delete;

public sealed record DeleteExchangeRateInput(DateOnly Date, string? IfMatch);

/// <summary>
/// UC-007: an admin deletes a rate with the version read (C10). Its bills fall back to the rate before it; with none, they are left
/// with no rate and count 0 until one is entered, and the warnings say how many (C11).
/// </summary>
public sealed class DeleteExchangeRateService(TakamuraDbContext db, ICurrentUser currentUser, IOptions<UsersOptions> options)
{
    public async Task<Result<IReadOnlyList<string>>> Handle(DeleteExchangeRateInput input, CancellationToken cancellationToken)
    {
        var stored = await Find(input, cancellationToken);
        return stored.IsFailed ? stored.ToResult() : await Remove(stored.Value, cancellationToken);
    }

    // The admin check, then the row, then its version (C10).
    private async Task<Result<ExchangeRate>> Find(DeleteExchangeRateInput input, CancellationToken cancellationToken)
    {
        var allowed = await ExchangeRateRules.Admin(db, currentUser, options, cancellationToken);
        if (allowed.IsFailed)
        {
            return allowed;
        }

        var stored = await db.ExchangeRates.SingleOrDefaultAsync(r => r.Date == input.Date, cancellationToken);
        if (stored is null)
        {
            return Result.Fail(new NotFoundError(ExchangeRateRules.Messages.Missing));
        }

        var current = RowVersions.Check(stored.RowVersion, input.IfMatch, ExchangeRateRules.Messages.Changed);
        return current.IsFailed ? current : stored;
    }

    private async Task<Result<IReadOnlyList<string>>> Remove(ExchangeRate stored, CancellationToken cancellationToken)
    {
        var earlier = await db.ExchangeRates.AnyAsync(r => r.Date < stored.Date, cancellationToken);
        var orphans = earlier ? 0 : await ExchangeRateRules.BillsFrom(db, stored.Date, cancellationToken);
        db.Remove(stored);
        await db.SaveChangesAsync(cancellationToken);
        IReadOnlyList<string> warnings = orphans > 0 ? [ExchangeRateRules.Bills(orphans, "now has no rate", "now have no rate")] : [];
        return Result.Ok(warnings);
    }
}
