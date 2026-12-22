using FluentResults;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Takamura.Application.Common;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.Users.Authenticate;

/// <summary>What the validated token says about the caller (UC-001); <paramref name="MayJoin"/> on the routes that take an invitation (UC-004).</summary>
public sealed record AuthenticateUserInput(string Subject, string? Email, string? Name, bool MayJoin = false);

/// <summary>
/// UC-001 steps 3–4: finds the user by subject, or creates them when their email is allowed (A1, A2), and signs them in.
/// </summary>
public sealed class AuthenticateUserService(TakamuraDbContext db, CurrentUser currentUser, IOptions<UsersOptions> options)
{
    public async Task<Result> Handle(AuthenticateUserInput input, CancellationToken cancellationToken)
    {
        var signedIn = await Identify(input, cancellationToken);
        if (signedIn.IsSuccess && signedIn.Value is { } userId)
        {
            currentUser.SignIn(userId);
        }

        return signedIn.ToResult();
    }

    // The user's id, or null for a newcomer who waits for an invitation.
    private async Task<Result<int?>> Identify(AuthenticateUserInput input, CancellationToken cancellationToken)
    {
        var email = input.Email?.Trim() ?? string.Empty;
        var user = await FindBySubject(input.Subject, cancellationToken);
        return await (user is null ? Arrive(input, email, cancellationToken) : SignInKnown(user, email, cancellationToken));
    }

    // A1: invite-only. Anyone else gets an account by accepting an invitation (UC-004): on those routes they wait as a newcomer (null).
    private async Task<Result<int?>> Arrive(AuthenticateUserInput input, string email, CancellationToken cancellationToken)
    {
        var newcomer = new Newcomer(input.Subject, email, DisplayName(input.Name, email));
        if (IsAllowed(email))
        {
            return (await UserAccounts.Create(db, newcomer, cancellationToken)).Id;
        }

        if (!input.MayJoin)
        {
            return Result.Fail(new ForbiddenError("You need an invitation to use Takamura"));
        }

        currentUser.Introduce(newcomer);
        return Result.Ok<int?>(null);
    }

    // Step 4: a new email in the token replaces the stored one; the display name is not touched.
    private async Task<Result<int?>> SignInKnown(User user, string email, CancellationToken cancellationToken)
    {
        if (user.Status == EntityStatus.Deleted)
        {
            return Result.Fail(new ForbiddenError("User is disabled"));
        }

        if (email.Length is > 0 and <= User.MaxEmailLength && email != user.Email)
        {
            await ChangeEmail(user, email, cancellationToken);
        }

        return user.Id;
    }

    // The same person's parallel requests all write the token's email; whichever saves first is as good as the rest.
    private async Task ChangeEmail(User user, string email, CancellationToken cancellationToken)
    {
        user.ChangeEmail(email);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
        }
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
}
