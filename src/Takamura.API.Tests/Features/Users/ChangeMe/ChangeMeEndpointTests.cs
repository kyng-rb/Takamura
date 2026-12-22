using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Takamura.Application.Tests;

namespace Takamura.API.Tests.Features.Users.ChangeMe;

// UC-002: PATCH api/me with If-Match → 200 with the profile and its new ETag; null is an error, a missing field is kept.
[Collection(SqlServerTests.Name)]
public sealed class ChangeMeEndpointTests(SqlServerFixture sql) : IDisposable
{
    private readonly TakamuraApi _api = new(sql.ConnectionString);

    [Fact]
    public async Task Changes_the_display_name_with_the_etag_read_and_tells_null_from_left_out()
    {
        var client = await _api.CreateClient(sql, await TestUsers.Create(sql, "Ana"));
        var uri = new Uri("/api/me", UriKind.Relative);
        var etag = (await client.GetAsync(uri)).Headers.ETag!.Tag;

        var nulled = await Patch(client, uri, etag, """{ "displayName": null }""");
        var kept = await Patch(client, uri, etag, "{}");
        var changed = await Patch(client, uri, etag, """{ "displayName": " Ana María " }""");

        await ProblemAssert.Is(nulled, HttpStatusCode.BadRequest, "Display name is required");
        Assert.Equal("Ana", (await kept.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("displayName").GetString());
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        Assert.Equal("Ana María", (await changed.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("displayName").GetString());
        Assert.NotEqual(etag, changed.Headers.ETag!.Tag);
    }

    public void Dispose() => _api.Dispose();

    private static async Task<HttpResponseMessage> Patch(HttpClient client, Uri uri, string etag, string json)
    {
        using var request = new HttpRequestMessage(HttpMethod.Patch, uri) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
        request.Headers.IfMatch.Add(new(etag));
        return await client.SendAsync(request);
    }
}
