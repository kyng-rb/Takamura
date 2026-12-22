using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Takamura.API.Tests;

public static class ProblemAssert
{
    /// <summary>The response is problem details with this status and detail (NFR-API-02).</summary>
    /// <summary>A DELETE answered 204 and the record's GET is 404 afterwards.</summary>
    public static async Task Gone(HttpResponseMessage deleted, HttpClient client, Uri record)
    {
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(record)).StatusCode);
    }

    public static async Task Is(HttpResponseMessage response, HttpStatusCode status, string detail)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal(detail, (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("detail").GetString());
    }
}
