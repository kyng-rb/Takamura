using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Takamura.Application.Tests;

namespace Takamura.API.Tests.Authentication;

// UC-001 and NFR-SEC-01: every route except health needs a valid Entra-shaped token with the scope access_as_user.
[Collection(SqlServerTests.Name)]
public sealed partial class AuthenticationTests(SqlServerFixture sql)
{
    private static readonly Uri Me = new("/api/me", UriKind.Relative);

    [Fact]
    public async Task A_request_without_a_token_is_401_problem_details()
    {
        using var api = new TakamuraApi(sql.ConnectionString);

        var response = await api.CreateClient().GetAsync(Me);

        await AssertProblem(response, HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData("signed with another key")]
    [InlineData("expired")]
    [InlineData("from another issuer")]
    [InlineData("for another audience")]
    [InlineData("not a token")]
    public async Task An_invalid_token_is_401(string why)
    {
        using var api = new TakamuraApi(sql.ConnectionString);
        var subject = await KnownSubject();

        var response = await api.CreateClient(InvalidToken(why, subject)).GetAsync(Me);

        Assert.True(response.StatusCode == HttpStatusCode.Unauthorized, why);
    }

    // Built inside the test: random keys and times in theory data would change the test's identity on every run.
    private static string InvalidToken(string why, string subject) => why switch
    {
        "signed with another key" => TestTokens.For(subject, key: new SymmetricSecurityKey(RandomNumberGenerator.GetBytes(32))),
        "expired" => TestTokens.For(subject, expires: DateTime.UtcNow.AddMinutes(-10)),
        "from another issuer" => TestTokens.For(subject, issuer: "someone-else"),
        "for another audience" => TestTokens.For(subject, audience: "another-api"),
        _ => "not-a-token",
    };

    [Fact]
    public async Task A_rejected_token_is_not_told_why()
    {
        using var api = new TakamuraApi(sql.ConnectionString);

        var response = await api.CreateClient(TestTokens.For(await KnownSubject(), expires: DateTime.UtcNow.AddMinutes(-10))).GetAsync(Me);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("Bearer", response.Headers.WwwAuthenticate.ToString());
    }

    [Fact]
    public async Task Without_configured_audiences_every_token_is_401()
    {
        using var api = new TakamuraApi(sql.ConnectionString, settings => settings.Remove(TakamuraApi.Bearer + "ValidAudiences:0"));
        var subject = await KnownSubject();

        var response = await api.CreateClient(TestTokens.For(subject, audience: "any-api")).GetAsync(Me);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Without_configured_issuers_every_token_is_401()
    {
        using var api = new TakamuraApi(sql.ConnectionString, settings => settings.Remove(TakamuraApi.Bearer + "ValidIssuer"));
        var subject = await KnownSubject();

        var response = await api.CreateClient(TestTokens.For(subject, issuer: "any-issuer")).GetAsync(Me);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task A_token_without_the_scope_is_403()
    {
        using var api = new TakamuraApi(sql.ConnectionString);
        var subject = await KnownSubject();

        var response = await api.CreateClient(TestTokens.For(subject, scope: "openid profile")).GetAsync(Me);

        await AssertProblem(response, HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task The_scope_is_also_read_from_the_scope_claim_of_local_dotnet_user_jwts_tokens()
    {
        using var api = new TakamuraApi(sql.ConnectionString);
        var subject = await KnownSubject();

        var response = await api.CreateClient(TestTokens.For(subject, scopeClaim: "scope", scope: "openid access_as_user")).GetAsync(Me);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task A_token_without_a_subject_is_401()
    {
        using var api = new TakamuraApi(sql.ConnectionString);

        var response = await api.CreateClient(TestTokens.For(subject: null, email: TestUsers.NewEmail())).GetAsync(Me);

        await AssertProblem(response, HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Without_configuration_the_subject_is_read_from_entras_oid_claim()
    {
        using var api = new TakamuraApi(sql.ConnectionString, settings => settings.Remove("Auth:SubjectClaim"));
        var subject = await KnownSubject();

        var response = await api.CreateClient(TestTokens.For(subject, subjectClaim: "oid")).GetAsync(Me);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task The_subject_is_read_from_the_configured_claim()
    {
        using var api = new TakamuraApi(sql.ConnectionString, settings => settings["Auth:SubjectClaim"] = "email");
        var subject = await KnownSubject();

        var response = await api.CreateClient(TestTokens.For("not-the-subject", email: subject)).GetAsync(Me);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task An_unknown_person_without_an_invitation_is_403_with_the_reason()
    {
        using var api = new TakamuraApi(sql.ConnectionString);

        var response = await api.CreateClient(TestTokens.For(TestUsers.NewSubject(), TestUsers.NewEmail())).GetAsync(Me);

        var problem = await AssertProblem(response, HttpStatusCode.Forbidden);
        Assert.Equal("You need an invitation to use Takamura", problem.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Every_api_route_needs_a_token()
    {
        using var api = new TakamuraApi(sql.ConnectionString);
        var client = api.CreateClient();
        var routes = api.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(e => e.RoutePattern.RawText?.StartsWith("api/", StringComparison.Ordinal) == true)
            .SelectMany(e => e.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods.Select(method => (method, e.RoutePattern)))
            .ToList();

        Assert.NotEmpty(routes);
        foreach (var (method, pattern) in routes)
        {
            var path = RouteParameter().Replace(pattern.RawText!, "1");
            using var request = new HttpRequestMessage(new HttpMethod(method), new Uri("/" + path, UriKind.Relative));

            var response = await client.SendAsync(request);

            Assert.True(response.StatusCode == HttpStatusCode.Unauthorized, $"{method} {pattern.RawText} answered {response.StatusCode}");
        }
    }

    [GeneratedRegex(@"\{[^}]+\}")]
    private static partial Regex RouteParameter();

    private async Task<string> KnownSubject()
    {
        var subject = TestUsers.NewSubject();
        await using var db = sql.CreateContext(new Application.Features.Users.CurrentUser());
        db.Users.Add(Application.Features.Users.User.Create(subject, subject, "Ana"));
        await db.SaveChangesAsync();
        return subject;
    }

    private static async Task<JsonElement> AssertProblem(HttpResponseMessage response, HttpStatusCode status)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal((int)status, problem.GetProperty("status").GetInt32());
        return problem;
    }
}
