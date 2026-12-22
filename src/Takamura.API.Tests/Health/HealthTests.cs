using System.Net;
using Takamura.Application.Tests;

namespace Takamura.API.Tests.Health;

// NFR-OPS-01: anonymous GET health checks the database connection.
[Collection(SqlServerTests.Name)]
public sealed class HealthTests(SqlServerFixture sql)
{
    private const string DatabaseDown = "Server=localhost,1;Database=None;User Id=sa;Password=x;Connect Timeout=1;TrustServerCertificate=True";

    [Fact]
    public async Task Health_is_200_when_the_database_answers()
    {
        using var api = new TakamuraApi(sql.ConnectionString);

        var response = await api.CreateClient().GetAsync(new Uri("/health", UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Health_is_503_when_the_database_is_down()
    {
        using var api = new TakamuraApi(DatabaseDown);

        var response = await api.CreateClient().GetAsync(new Uri("/health", UriKind.Relative));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    [Fact]
    public async Task An_unexpected_failure_is_500_problem_details_without_internals()
    {
        using var api = new TakamuraApi(DatabaseDown);

        var response = await api.CreateClient(TestTokens.For(TestUsers.NewSubject())).GetAsync(new Uri("/api/me", UriKind.Relative));

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.DoesNotContain("SqlException", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public void The_api_does_not_start_without_a_connection_string()
    {
        using var api = new TakamuraApi(connectionString: null);

        var error = Assert.Throws<InvalidOperationException>(() => api.CreateClient());

        Assert.Equal("ConnectionStrings:TakamuraConnectionString is required", error.Message);
    }
}
