using Takamura.Application.Common;

namespace Takamura.Application.Features.Users;

/// <summary>A person who calls the API (UC-001). Only subject, email and display name are stored (NFR-PRIV-01).</summary>
public sealed class User : EntityBase
{
    public const int MaxEmailLength = 254;

    public const int MaxDisplayNameLength = 100;

    private User(string externalSubject, string email, string displayName)
    {
        ExternalSubject = externalSubject;
        Email = email;
        DisplayName = displayName;
    }

    /// <summary>The identity provider's stable id for the person (<c>oid</c> in Entra). Identity is this, not the email.</summary>
    public string ExternalSubject { get; private set; }

    public string Email { get; private set; }

    public string DisplayName { get; private set; }

    public static User Create(string externalSubject, string email, string displayName) =>
        new(externalSubject, email, displayName);

    public void ChangeEmail(string email) => Email = email;

    /// <summary>UC-002: after the first sign-in the display name belongs to the user.</summary>
    public void Rename(string displayName) => DisplayName = displayName;
}
