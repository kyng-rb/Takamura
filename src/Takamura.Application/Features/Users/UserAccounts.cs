using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.Users;

/// <summary>Creating an account, for a first sign-in (UC-001 A1) and for accepting an invitation (UC-004).</summary>
internal static class UserAccounts
{
    /// <summary>A4: when two first requests race, the loser reads the row the winner created.</summary>
    public static async Task<User> Create(TakamuraDbContext db, Newcomer newcomer, CancellationToken cancellationToken)
    {
        var user = User.Create(newcomer.Subject, newcomer.Email, newcomer.DisplayName);
        db.Users.Add(user);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return user;
        }
        catch (DbUpdateException exception) when (exception.IsUniqueViolation())
        {
            db.Entry(user).State = EntityState.Detached;
            return await db.Users.SingleAsync(u => u.ExternalSubject == newcomer.Subject, cancellationToken);
        }
    }
}
