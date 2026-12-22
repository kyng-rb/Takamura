using System.Net;
using System.Text.Json;
using Takamura.Application.Tests;

namespace Takamura.API.Tests.Health;

// NFR-API-04: the OpenAPI document and the Scalar reference are served.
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
    public async Task The_scalar_reference_is_served()
    {
        using var api = new TakamuraApi(sql.ConnectionString);

        var response = await api.CreateClient().GetAsync(new Uri("/scalar/v1", UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
