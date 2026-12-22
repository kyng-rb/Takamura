using System.Net;
using System.Text.Json;
using Takamura.Application.Tests;

namespace Takamura.API.Tests.Health;

// NFR-API-04: the OpenAPI document and the Scalar reference are served, and every operation is documented.
[Collection(SqlServerTests.Name)]
public sealed class ApiDocumentationTests(SqlServerFixture sql)
{
    [Fact]
    public async Task The_openapi_document_is_served()
    {
        using var api = new TakamuraApi(sql.ConnectionString);

        var response = await api.CreateClient().GetAsync(new Uri("/openapi/v1.json", UriKind.Relative));
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.StartsWith("3.", document.RootElement.GetProperty("openapi").GetString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Every_operation_has_a_summary_a_tag_and_an_id()
    {
        using var api = new TakamuraApi(sql.ConnectionString);
        using var document = JsonDocument.Parse(await api.CreateClient().GetStringAsync(new Uri("/openapi/v1.json", UriKind.Relative)));

        var operations = document.RootElement.GetProperty("paths").EnumerateObject()
            .SelectMany(path => path.Value.EnumerateObject().Select(operation => (Name: $"{operation.Name} {path.Name}", operation.Value)))
            .Where(operation => operation.Name.Contains("/api/", StringComparison.Ordinal))
            .ToList();

        Assert.NotEmpty(operations);
        Assert.All(operations, operation =>
        {
            Assert.False(string.IsNullOrWhiteSpace(Text(operation.Value, "summary")), $"{operation.Name} has no summary");
            Assert.True(operation.Value.TryGetProperty("tags", out _), $"{operation.Name} has no tag");
            Assert.False(string.IsNullOrWhiteSpace(Text(operation.Value, "operationId")), $"{operation.Name} has no name");
            Assert.True(operation.Value.GetProperty("responses").TryGetProperty("401", out _), $"{operation.Name} doesn't declare 401");
        });
        var names = operations.Select(operation => Text(operation.Value, "operationId")).ToList();
        Assert.Equal(names.Count, names.Distinct(StringComparer.Ordinal).Count());
    }

    private static string? Text(JsonElement operation, string property) =>
        operation.TryGetProperty(property, out var value) ? value.GetString() : null;

    [Theory]
    [InlineData("/openapi/v1.json")]
    [InlineData("/scalar/v1")]
    public async Task Outside_development_the_documentation_is_not_public(string path)
    {
        using var api = new TakamuraApi(sql.ConnectionString, environment: "Staging");

        var response = await api.CreateClient().GetAsync(new Uri(path, UriKind.Relative));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task The_scalar_reference_is_served()
    {
        using var api = new TakamuraApi(sql.ConnectionString);

        var response = await api.CreateClient().GetAsync(new Uri("/scalar/v1", UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
