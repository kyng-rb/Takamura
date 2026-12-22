using System.Net.Http.Json;

namespace Takamura.API.Tests;

public static class HttpVersions
{
    /// <summary>Sends a write that names the version it read (C10).</summary>
    public static async Task<HttpResponseMessage> Send(this HttpClient client, HttpMethod method, Uri uri, string ifMatch, object? body = null)
    {
        using var request = new HttpRequestMessage(method, uri) { Content = body is null ? null : JsonContent.Create(body) };
        request.Headers.TryAddWithoutValidation("If-Match", ifMatch);
        return await client.SendAsync(request);
    }
}
