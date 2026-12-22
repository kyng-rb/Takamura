namespace Takamura.Application.Features.Users;

/// <summary>Who is calling, for the services that act on their behalf (UC-001 step 3).</summary>
public interface ICurrentUser
{
    /// <summary>The signed-in user's id. Throws when nobody is signed in: a service reached without authentication is a bug.</summary>
    int Id { get; }
}

/// <summary>One per request (scoped). Only authentication signs a user in; the DbContext reads it for authorship and filters.</summary>
public sealed class CurrentUser : ICurrentUser
{
    public int? SignedInId { get; private set; }

    public int Id => SignedInId ?? throw new InvalidOperationException("No user is signed in");

    public void SignIn(int userId) => SignedInId = userId;
}
