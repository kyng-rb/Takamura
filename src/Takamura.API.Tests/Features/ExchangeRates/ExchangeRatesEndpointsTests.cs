using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Takamura.Application.Tests;

namespace Takamura.API.Tests.Features.ExchangeRates;

// UC-007 and UC-008 over HTTP. Rates are universal: the test clears them before and after itself.
[Collection(SqlServerTests.Name)]
public sealed class ExchangeRatesEndpointsTests(SqlServerFixture sql)
{
    [Fact]
    public async Task An_admin_records_replaces_and_deletes_a_rate_and_anyone_reads_it()
    {
        await TestRates.Clear(sql);
        try
        {
            var admin = await TestUsers.Create(sql, "Admin");
            var email = (await TestUsers.Read(sql, admin)).Email;
            using var api = new TakamuraApi(sql.ConnectionString, s => s["Auth:AdminEmails:0"] = email);
            var client = await api.CreateClient(sql, admin);
            var someone = await api.CreateClient(sql, await TestUsers.Create(sql));
            var uri = new Uri("/api/exchange-rates/2004-01-15", UriKind.Relative);

            var created = await client.PutAsJsonAsync(uri, new { rate = 36.6243m });
            var forbidden = await someone.PutAsJsonAsync(uri, new { rate = 1m });
            var resolved = await someone.GetAsync(new Uri("/api/exchange-rates/2004-03-01", UriKind.Relative));
            var exact = await client.GetAsync(uri);
            var replaced = await client.Send(HttpMethod.Put, uri, exact.Headers.ETag!.Tag, new { rate = 36.7m });
            var list = await someone.GetFromJsonAsync<JsonElement>(new Uri("/api/exchange-rates?from=2004-01-01", UriKind.Relative));
            var deleted = await client.Send(HttpMethod.Delete, uri, replaced.Headers.ETag!.Tag);

            Assert.Equal(HttpStatusCode.Created, created.StatusCode);
            Assert.Equal(new Uri("/api/exchange-rates/2004-01-15", UriKind.Relative), created.Headers.Location);
            Assert.NotNull(created.Headers.ETag);
            Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
            var body = await resolved.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(("2004-01-15", 36.6243m, true), (body.GetProperty("rateDate").GetString(), body.GetProperty("rate").GetDecimal(), body.GetProperty("stale").GetBoolean()));
            Assert.Null(resolved.Headers.ETag);
            Assert.False(body.TryGetProperty("rowVersion", out _));
            Assert.Equal(HttpStatusCode.OK, replaced.StatusCode);
            Assert.Equal(36.7m, Assert.Single(list.GetProperty("items").EnumerateArray()).GetProperty("rate").GetDecimal());
            Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await someone.GetAsync(uri)).StatusCode);
        }
        finally
        {
            await TestRates.Clear(sql);
        }
    }
}
