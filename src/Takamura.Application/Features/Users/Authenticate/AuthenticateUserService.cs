using FluentResults;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Takamura.Application.Common;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.Users.Authenticate;

/// <summary>What the validated token says about the caller (UC-001).</summary>
public sealed record AuthenticateUserInput(string Subject, string? Email, string? Name);

/// <summary>
/// UC-001 steps 3–4: finds the user by subject, or creates them when their email is allowed (A1, A2), and signs them in.
/// </summary>
public sealed class AuthenticateUserService(TakamuraDbContext db, CurrentUser currentUser, IOptions<UsersOptions> options)
{
    public async Task<Result> Handle(AuthenticateUserInput input, CancellationToken cancellationToken)
    {
        var email = input.Email?.Trim() ?? string.Empty;
        var user = await FindBySubject(input.Subject, cancellationToken);

        if (user is null)
        {
            if (!IsAllowed(email))
            {
                return Result.Fail(new ForbiddenError("You need an invitation to use Takamura"));
            }

            user = await Create(input.Subject, email, DisplayName(input.Name, email), cancellationToken);
        }
        else if (user.Status == EntityStatus.Deleted)
        {
            return Result.Fail(new ForbiddenError("User is disabled"));
        }
        else if (email.Length > 0 && email != user.Email)
        {
            user.ChangeEmail(email);
            await db.SaveChangesAsync(cancellationToken);
        }

        currentUser.SignIn(user.Id);
        return Result.Ok();
    }

    // Deleted users are found too: they stay disabled instead of signing up again.
    private Task<User?> FindBySubject(string subject, CancellationToken cancellationToken) =>
        db.Users.IgnoreQueryFilters([TakamuraDbContext.SoftDeleteFilter])
            .SingleOrDefaultAsync(u => u.ExternalSubject == subject, cancellationToken);

    private bool IsAllowed(string email) =>
        options.Value.AllowedEmails.Any(allowed => string.Equals(allowed, email, StringComparison.OrdinalIgnoreCase));

    // A2: the token's name, or the part of the email before '@'. Taken only here; afterwards it is the user's (UC-002).
    private static string DisplayName(string? name, string email)
    {
        var displayName = string.IsNullOrWhiteSpace(name) ? email.Split('@')[0] : name.Trim();
        return displayName.Length > User.MaxDisplayNameLength ? displayName[..User.MaxDisplayNameLength] : displayName;
    }

    // A4: when two first requests race, the loser reads the row the winner created.
    private async Task<User> Create(string subject, string email, string displayName, CancellationToken cancellationToken)
    {
        var user = User.Create(subject, email, displayName);
        db.Users.Add(user);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return user;
        }
        catch (DbUpdateException exception) when (exception.IsUniqueViolation())
        {
            db.ChangeTracker.Clear();
            return await db.Users.SingleAsync(u => u.ExternalSubject == subject, cancellationToken);
        }
    }
}
