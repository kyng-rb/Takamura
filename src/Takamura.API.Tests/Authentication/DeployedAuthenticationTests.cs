using System.Net;
using Takamura.Application.Tests;

namespace Takamura.API.Tests.Authentication;

// DEC-003, "Before deploying to Azure": what is fine for local tokens is refused once deployed.
[Collection(SqlServerTests.Name)]
public sealed class DeployedAuthenticationTests(SqlServerFixture sql)
{
    private const string Authority = TakamuraApi.Bearer + "Authority";

    [Theory]
    [InlineData(null)]
    [InlineData("not an address")]
    [InlineData("http://tenant.test/3f7f5667-d2a7-4611-9446-6b719e28140c/v2.0")]
    [InlineData("https://login.microsoftonline.com/common/v2.0")]
    [InlineData("https://login.microsoftonline.com/organizations/v2.0")]
    public void It_does_not_start_without_the_authority_of_one_tenant(string? authority)
    {
        using var api = TakamuraApi.Deployed(sql.ConnectionString, settings => settings[Authority] = authority);

        Assert.Equal(Authority + " must be the https address of one tenant", Assert.Throws<InvalidOperationException>(() => api.CreateClient()).Message);
    }

    [Fact]
    public void It_does_not_start_with_a_local_signing_key()
    {
        using var api = TakamuraApi.Deployed(sql.ConnectionString, settings => settings[TakamuraApi.Bearer + "SigningKeys:0:Value"] = "bG9jYWw=");

        Assert.Equal(TakamuraApi.Bearer + "SigningKeys is only for local tokens", Assert.Throws<InvalidOperationException>(() => api.CreateClient()).Message);
    }

    [Fact]
    public async Task A_token_like_entras_reaches_the_api()
    {
        using var api = TakamuraApi.Deployed(sql.ConnectionString);

        Assert.Equal("You need an invitation to use Takamura", await Detail(api, TestTokens.For(TestUsers.NewSubject(), TestUsers.NewEmail(), key: TestTokens.EntraKey)));
    }

    [Fact]
    public async Task A_token_signed_like_a_local_one_is_401()
    {
        using var api = TakamuraApi.Deployed(sql.ConnectionString);

        var response = await api.CreateClient(TestTokens.For(TestUsers.NewSubject())).GetAsync(new Uri("/api/me", UriKind.Relative));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task The_scope_claim_of_local_tokens_is_not_enough()
    {
        using var api = TakamuraApi.Deployed(sql.ConnectionString);

        Assert.NotEqual("You need an invitation to use Takamura", await Detail(api, TestTokens.For(TestUsers.NewSubject(), scopeClaim: "scope", key: TestTokens.EntraKey)));
    }

    private static async Task<string?> Detail(TakamuraApi api, string token)
    {
        var response = await api.CreateClient(token).GetAsync(new Uri("/api/me", UriKind.Relative));
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        using var problem = System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return problem.RootElement.TryGetProperty("detail", out var detail) ? detail.GetString() : null;
    }
}
