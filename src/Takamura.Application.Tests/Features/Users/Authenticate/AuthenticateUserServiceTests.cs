using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Takamura.Application.Common;
using Takamura.Application.Features.Users;
using Takamura.Application.Features.Users.Authenticate;

namespace Takamura.Application.Tests.Features.Users.Authenticate;

// UC-001: who is calling, from the token's subject. Sign-up is invite-only: unknown people get in only through Auth:AllowedEmails.
[Collection(SqlServerTests.Name)]
public sealed class AuthenticateUserServiceTests(SqlServerFixture sql)
{
    [Fact]
    public async Task A_known_subject_signs_in_as_that_user()
    {
        var (subject, email) = (TestUsers.NewSubject(), TestUsers.NewEmail());
        var id = await SignUp(subject, email, "Ana");

        var (result, signedIn) = await Authenticate(new(subject, email, "Ana"));

        Assert.True(result.IsSuccess);
        Assert.Equal(id, signedIn);
    }

    [Fact]
    public async Task A_new_email_in_the_token_updates_the_user_but_the_display_name_stays_theirs()
    {
        var subject = TestUsers.NewSubject();
        var id = await SignUp(subject, TestUsers.NewEmail(), "Ana");
        var newEmail = TestUsers.NewEmail();

        await Authenticate(new(subject, newEmail, "Ana María"));

        var user = await Read(id);
        Assert.Equal((newEmail, "Ana"), (user.Email, user.DisplayName));
    }

    [Fact]
    public async Task A_token_without_email_keeps_the_stored_email()
    {
        var (subject, email) = (TestUsers.NewSubject(), TestUsers.NewEmail());
        var id = await SignUp(subject, email, "Ana");

        var (result, _) = await Authenticate(new(subject, Email: "  ", Name: null));

        Assert.True(result.IsSuccess);
        Assert.Equal(email, (await Read(id)).Email);
    }

    [Fact]
    public async Task An_unknown_subject_whose_email_is_allowed_becomes_a_new_user()
    {
        var (subject, email) = (TestUsers.NewSubject(), TestUsers.NewEmail());

        var (result, signedIn) = await Authenticate(new(subject, $" {email.ToUpperInvariant()} ", "  Ana López  "), allowed: email);

        Assert.True(result.IsSuccess);
        var user = await Read(Assert.NotNull(signedIn));
        Assert.Equal((subject, email.ToUpperInvariant(), "Ana López"), (user.ExternalSubject, user.Email, user.DisplayName));
    }

    [Fact]
    public async Task A_new_user_without_a_name_in_the_token_is_called_by_the_start_of_their_email()
    {
        var subject = TestUsers.NewSubject();

        var (_, signedIn) = await Authenticate(new(subject, "ana.lopez@example.com", Name: " "), allowed: "ana.lopez@example.com");

        Assert.Equal("ana.lopez", (await Read(Assert.NotNull(signedIn))).DisplayName);
    }

    [Fact]
    public async Task A_new_users_name_is_cut_to_100_characters()
    {
        var email = TestUsers.NewEmail();

        var (_, signedIn) = await Authenticate(new(TestUsers.NewSubject(), email, new string('a', 101)), allowed: email);

        Assert.Equal(new string('a', 100), (await Read(Assert.NotNull(signedIn))).DisplayName);
    }

    [Theory]
    [InlineData("someone.else@example.com")]
    [InlineData(null)]
    public async Task An_unknown_subject_without_an_allowed_email_needs_an_invitation(string? email)
    {
        var subject = TestUsers.NewSubject();

        var (result, signedIn) = await Authenticate(new(subject, email, "Ana"), allowed: TestUsers.NewEmail());

        var error = Assert.IsType<ForbiddenError>(Assert.Single(result.Errors));
        Assert.Equal("You need an invitation to use Takamura", error.Message);
        Assert.Null(signedIn);
        await using var db = sql.CreateContext(new CurrentUser());
        Assert.False(await db.Users.AnyAsync(u => u.ExternalSubject == subject));
    }

    [Fact]
    public async Task A_deleted_user_is_disabled()
    {
        var (subject, email) = (TestUsers.NewSubject(), TestUsers.NewEmail());
        var id = await SignUp(subject, email, "Ana");
        await TestUsers.MarkDeleted(sql, id);

        var (result, signedIn) = await Authenticate(new(subject, email, "Ana"), allowed: email);

        var error = Assert.IsType<ForbiddenError>(Assert.Single(result.Errors));
        Assert.Equal("User is disabled", error.Message);
        Assert.Null(signedIn);
    }

    [Fact]
    public async Task Simultaneous_first_sign_ins_create_one_user()
    {
        var (subject, email) = (TestUsers.NewSubject(), TestUsers.NewEmail());

        var attempts = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => Authenticate(new(subject, email, "Ana"), allowed: email)));

        Assert.All(attempts, attempt => Assert.True(attempt.Result.IsSuccess));
        var id = Assert.Single(attempts.Select(a => a.SignedIn).Distinct());
        await using var db = sql.CreateContext(new CurrentUser());
        Assert.Equal(id, await db.Users.Where(u => u.ExternalSubject == subject).Select(u => u.Id).SingleAsync());
    }

    private async Task<int> SignUp(string subject, string email, string name)
    {
        var (result, signedIn) = await Authenticate(new(subject, email, name), allowed: email);
        Assert.True(result.IsSuccess);
        return Assert.NotNull(signedIn);
    }

    private async Task<(FluentResults.Result Result, int? SignedIn)> Authenticate(AuthenticateUserInput input, string? allowed = null)
    {
        await using var db = sql.CreateContext(new CurrentUser());
        var currentUser = new CurrentUser();
        var options = new UsersOptions();
        if (allowed is not null)
        {
            options.AllowedEmails.Add(allowed);
        }

        var result = await new AuthenticateUserService(db, currentUser, Options.Create(options)).Handle(input, CancellationToken.None);
        return (result, currentUser.SignedInId);
    }

    private async Task<User> Read(int id)
    {
        await using var db = sql.CreateContext(new CurrentUser());
        return await db.Users.AsNoTracking().SingleAsync(u => u.Id == id);
    }
}
