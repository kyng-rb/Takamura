namespace Takamura.Application.Features.Users;

/// <summary>Who is calling, for the services that act on their behalf (UC-001 step 3).</summary>
public interface ICurrentUser
{
    /// <summary>The signed-in user's id. Throws when nobody is signed in: a service reached without authentication is a bug.</summary>
    int Id { get; }
}

/// <summary>
/// Someone the identity provider vouches for who has no account yet (UC-001 A1, UC-004): only the invitation routes let them in,
/// and accepting creates their account from this.
/// </summary>
public sealed record Newcomer(string Subject, string Email, string DisplayName);

/// <summary>One per request (scoped). Only authentication signs a user in; the DbContext reads it for authorship and filters.</summary>
public sealed class CurrentUser : ICurrentUser
{
    public int? SignedInId { get; private set; }

    public int Id => SignedInId ?? throw new InvalidOperationException("No user is signed in");

    /// <summary>A newcomer on a route that takes an invitation; nobody is signed in yet.</summary>
    public Newcomer? Newcomer { get; private set; }

    public void SignIn(int userId) => SignedInId = userId;

    public void Introduce(Newcomer newcomer) => Newcomer = newcomer;
}
