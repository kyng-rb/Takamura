using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Takamura.Application.Tests;

namespace Takamura.API.Tests.Protection;

// DEC-024: once deployed, the API's origin serves the web client too, so CORS stays closed.
[Collection(SqlServerTests.Name)]
public sealed class WebClientTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("takamura-web");
    private readonly TakamuraApi _api;
    private readonly WebApplicationFactory<Program> _deployed;

    public WebClientTests(SqlServerFixture sql)
    {
        File.WriteAllText(Path.Combine(_root.FullName, "index.html"), "<title>Takamura</title>");
        _api = TakamuraApi.Deployed(sql.ConnectionString);
        _deployed = _api.WithWebHostBuilder(builder => builder.UseWebRoot(_root.FullName));
        _deployed.ClientOptions.BaseAddress = _api.ClientOptions.BaseAddress;
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/budgets/7?month=2027-01")]
    [InlineData("/join")]
    public async Task Every_address_of_the_web_client_opens_it_without_a_token(string address)
    {
        var response = await Get(address);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("<title>Takamura</title>", await response.Content.ReadAsStringAsync());
        // An old page would ask for files the last release removed.
        Assert.True(response.Headers.CacheControl?.NoCache);
    }

    [Theory]
    [InlineData("/api/nothing")]
    [InlineData("/api")]
    [InlineData("/openapi/v1.json")]
    [InlineData("/scalar/v1")]
    [InlineData("/missing.js")]
    public async Task What_is_not_the_web_client_does_not_open_it(string address) =>
        Assert.Equal(HttpStatusCode.Unauthorized, (await Get(address)).StatusCode);

    [Fact]
    public async Task The_page_may_only_load_its_own_files_and_talk_to_itself_and_the_sign_in()
    {
        var headers = (await Get("/")).Headers;

        Assert.Equal(
            [
                "default-src 'self'",
                "connect-src 'self' https://tenant.test",
                "img-src 'self' blob: data:",
                "style-src 'self' 'unsafe-inline'",
                "font-src 'self' data:",
                "object-src 'none'",
                "base-uri 'none'",
                "form-action 'self'",
                "frame-ancestors 'none'",
            ],
            headers.GetValues("Content-Security-Policy").Single().Split("; "));
        Assert.Equal("nosniff", headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("no-referrer", headers.GetValues("Referrer-Policy").Single());
    }

    public void Dispose()
    {
        _deployed.Dispose();
        _api.Dispose();
        _root.Delete(recursive: true);
    }

    private Task<HttpResponseMessage> Get(string address) => _deployed.CreateClient().GetAsync(new Uri(address, UriKind.Relative));
}
