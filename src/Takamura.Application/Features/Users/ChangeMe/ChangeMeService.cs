using FluentResults;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Features.Users.RetrieveMe;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.Users.ChangeMe;

/// <summary><paramref name="SendsDisplayName"/> tells a field left out (kept) from one sent as null (an error).</summary>
public sealed record ChangeMeInput(bool SendsDisplayName, string? DisplayName, string? IfMatch);

/// <summary>UC-002: the caller sets the display name other members see, with the version read (C10). Email stays the identity provider's.</summary>
public sealed class ChangeMeService(TakamuraDbContext db, ICurrentUser currentUser)
{
    public async Task<Result<RetrieveMeOutput>> Handle(ChangeMeInput input, CancellationToken cancellationToken)
    {
        var name = input.SendsDisplayName ? Text.Required(input.DisplayName, "Display name", User.MaxDisplayNameLength) : Result.Ok(string.Empty);
        if (name.IsFailed)
        {
            return name.ToResult();
        }

        var user = await db.Users.SingleAsync(u => u.Id == currentUser.Id, cancellationToken);
        var current = RowVersions.Check(user.RowVersion, input.IfMatch, "Profile was changed by someone else");
        if (current.IsFailed)
        {
            return current;
        }

        if (input.SendsDisplayName)
        {
            user.Rename(name.Value);
            await db.SaveChangesAsync(cancellationToken);
        }

        return new RetrieveMeOutput(user.Id, user.Email, user.DisplayName, RowVersions.Format(user.RowVersion));
    }
}
