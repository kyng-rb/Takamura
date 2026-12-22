using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Takamura.Application.Tests;

namespace Takamura.API.Tests.Features.Users.RetrieveMe;

// UC-002: GET api/me → 200 { id, email, displayName, rowVersion } with ETag (C10).
[Collection(SqlServerTests.Name)]
public sealed class RetrieveMeEndpointTests(SqlServerFixture sql)
{
    [Fact]
    public async Task Returns_the_profile_with_its_version_as_etag()
    {
        var email = TestUsers.NewEmail();
        using var api = new TakamuraApi(sql.ConnectionString, settings => settings["Auth:AllowedEmails:0"] = email);

        var response = await api.CreateClient(TestTokens.For(TestUsers.NewSubject(), email, "Ana López")).GetAsync(new Uri("/api/me", UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var me = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(me.GetProperty("id").GetInt32() > 0);
        Assert.Equal((email, "Ana López"), (me.GetProperty("email").GetString(), me.GetProperty("displayName").GetString()));
        Assert.Equal($"\"{me.GetProperty("rowVersion").GetString()}\"", response.Headers.ETag?.Tag);
    }
}
