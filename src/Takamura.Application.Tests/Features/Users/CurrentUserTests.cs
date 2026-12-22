using Takamura.Application.Features.Users;

namespace Takamura.Application.Tests.Features.Users;

// UC-001 step 3: a service reached with nobody signed in is a bug, and says so instead of acting as user 0.
public sealed class CurrentUserTests
{
    [Fact]
    public void Asking_for_the_id_with_nobody_signed_in_fails_clearly()
    {
        var error = Assert.Throws<InvalidOperationException>(() => new CurrentUser().Id);

        Assert.Equal("No user is signed in", error.Message);
    }
}
