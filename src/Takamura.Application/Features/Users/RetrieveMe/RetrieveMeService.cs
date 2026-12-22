using FluentResults;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.Users.RetrieveMe;

public sealed record RetrieveMeOutput(int Id, string Email, string DisplayName, string RowVersion) : IVersioned;

/// <summary>UC-001 step 5 / UC-002: the caller's own profile.</summary>
public sealed class RetrieveMeService(TakamuraDbContext db, ICurrentUser currentUser)
{
    public async Task<Result<RetrieveMeOutput>> Handle(CancellationToken cancellationToken)
    {
        var me = await db.Users.AsNoTracking()
            .Where(u => u.Id == currentUser.Id)
            .Select(u => new { u.Id, u.Email, u.DisplayName, u.RowVersion })
            .SingleAsync(cancellationToken);
        return new RetrieveMeOutput(me.Id, me.Email, me.DisplayName, RowVersions.Format(me.RowVersion));
    }
}
