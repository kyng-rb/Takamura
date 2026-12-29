using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Takamura.Application.Tests;

namespace Takamura.API.Tests.Protection;

// NFR-SEC-07 and NFR-SEC-08: a limit per user, and https only once deployed.
[Collection(SqlServerTests.Name)]
public sealed class WebProtectionTests(SqlServerFixture sql)
{
    private static readonly Uri Me = new("/api/me", UriKind.Relative);
    private static readonly Uri Health = new("/health", UriKind.Relative);

    [Fact]
    public async Task The_301st_request_of_a_user_in_a_minute_is_429_and_other_users_go_on()
    {
        using var api = new TakamuraApi(sql.ConnectionString);
        var busy = api.CreateClient(TestTokens.For(TestUsers.NewSubject()));
        for (var i = 0; i < 300; i++)
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await busy.GetAsync(Me)).StatusCode);
        }

        var refused = await busy.GetAsync(Me);
        var other = await api.CreateClient(TestTokens.For(TestUsers.NewSubject())).GetAsync(Me);

        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
        Assert.Equal("application/problem+json", refused.Content.Headers.ContentType?.MediaType);
        Assert.Equal(HttpStatusCode.Forbidden, other.StatusCode);
    }

    [Fact]
    public async Task Deployed_http_is_redirected_to_https()
    {
        using var api = TakamuraApi.Deployed(sql.ConnectionString);
        api.ClientOptions.BaseAddress = new Uri("http://takamura.test");

        var response = await api.CreateClient().GetAsync(Health);

        Assert.Equal(HttpStatusCode.TemporaryRedirect, response.StatusCode);
        Assert.Equal(new Uri("https://takamura.test/health"), response.Headers.Location);
    }

    // App Service ends https itself and tells the API with X-Forwarded-Proto: redirecting again would never end.
    [Fact]
    public async Task Deployed_a_request_that_reached_app_service_by_https_is_answered_with_hsts()
    {
        using var api = TakamuraApi.Deployed(sql.ConnectionString);
        using var azure = api.WithWebHostBuilder(builder => builder.ConfigureTestServices(services => services.AddSingleton<IStartupFilter, FromAnotherMachine>()));
        azure.ClientOptions.BaseAddress = new Uri("http://takamura.test");
        using var request = new HttpRequestMessage(HttpMethod.Get, Health);
        request.Headers.Add("X-Forwarded-Proto", "https");

        var response = await azure.CreateClient().SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.Contains("Strict-Transport-Security"));
    }

    // The in-memory server has no caller address, and without one the header is trusted whatever the settings say.
    private sealed class FromAnotherMachine : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((http, following) =>
            {
                http.Connection.RemoteIpAddress = IPAddress.Parse("203.0.113.9");
                return following(http);
            });
            next(app);
        };
    }
}
