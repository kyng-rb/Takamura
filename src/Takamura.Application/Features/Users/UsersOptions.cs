namespace Takamura.Application.Features.Users;

/// <summary>The <c>Auth</c> configuration section (NFR-OPS-04): configuration, not code.</summary>
public sealed class UsersOptions
{
    public const string Section = "Auth";

    /// <summary>Emails that may sign up without an invitation, compared ignoring case (UC-001 A1). How the first user gets in.</summary>
    public IList<string> AllowedEmails { get; } = [];

    /// <summary>Emails of the admins, who keep the universal exchange rate (DEC-017, UC-007), compared ignoring case.</summary>
    public IList<string> AdminEmails { get; } = [];
}
