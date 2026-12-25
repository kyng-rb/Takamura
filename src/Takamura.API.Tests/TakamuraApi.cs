using System.Net.Http.Headers;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Takamura.API.Tests;

/// <summary>
/// The real API in memory, pointed at the given connection string, trusting <see cref="TestTokens"/>.
/// Settings are the ones an Entra deployment has (issuer, audience, subject claim); <paramref name="change"/> alters them.
/// </summary>
public sealed class TakamuraApi(
    string? connectionString,
    Action<IDictionary<string, string?>>? change = null,
    string environment = "Testing")
    : WebApplicationFactory<Program>
{
    public const string Bearer = "Authentication:Schemes:Bearer:";

    /// <summary>A client signed in as a user the test arranged with <c>TestUsers</c>.</summary>
    public async Task<HttpClient> CreateClient(Application.Tests.SqlServerFixture sql, int userId)
    {
        await using var db = sql.CreateContext(new());
        var subject = db.Users.Where(u => u.Id == userId).Select(u => u.ExternalSubject).Single();
        return CreateClient(TestTokens.For(subject));
    }

    public HttpClient CreateClient(string token)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        var settings = new Dictionary<string, string?>
        {
            ["ConnectionStrings:TakamuraConnectionString"] = connectionString ?? string.Empty,
            [Bearer + "ValidIssuer"] = TestTokens.Issuer,
            [Bearer + "ValidAudiences:0"] = TestTokens.Audience,
            ["Auth:SubjectClaim"] = "sub",

            // UC-030: the tests run schedules themselves; a background run would touch other tests' schedules.
            ["ScheduledBills:Enabled"] = "false",
            ["BillImages:Enabled"] = "false",

            // Only the tests about images have a real one (AzuriteFixture); this one is never reached.
            ["ConnectionStrings:TakamuraImages"] = "BlobEndpoint=https://unused.invalid;SharedAccessSignature=sig=none",
        };
        change?.Invoke(settings);

        builder.UseEnvironment(environment);
        foreach (var (key, value) in settings)
        {
            builder.UseSetting(key, value);
        }

        // Entra publishes its keys; here the test key is trusted directly.
        builder.ConfigureTestServices(services => services.Configure<JwtBearerOptions>(
            JwtBearerDefaults.AuthenticationScheme,
            options => options.TokenValidationParameters.IssuerSigningKey = TestTokens.SigningKey));
    }
}
