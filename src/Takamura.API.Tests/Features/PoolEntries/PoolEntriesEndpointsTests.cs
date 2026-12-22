using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Takamura.Application.Tests;

namespace Takamura.API.Tests.Features.PoolEntries;

// UC-017, UC-018 over HTTP: routes (DEC-019), ETag and If-Match (C10), problem details.
[Collection(SqlServerTests.Name)]
public sealed class PoolEntriesEndpointsTests(SqlServerFixture sql) : IDisposable
{
    private readonly TakamuraApi _api = new(sql.ConnectionString);

    [Fact]
    public async Task Records_reads_corrects_and_deletes_an_entry_by_its_version()
    {
        var (client, budget) = await OwnBudget();

        var created = await client.PostAsJsonAsync(new Uri($"/api/budgets/{budget}/pool-entries", UriKind.Relative), new { date = "2026-12-01", description = "Salario", amount = 1000 });
        var location = created.Headers.Location!;
        var read = await client.GetAsync(location);
        var noVersion = await client.PatchAsJsonAsync(location, new { amount = 900 });
        var stale = await Send(client, HttpMethod.Patch, location, "\"1\"", new { amount = 900 });
        var patched = await Send(client, HttpMethod.Patch, location, read.Headers.ETag!.Tag, new { amount = 900 });
        var deleted = await Send(client, HttpMethod.Delete, location, patched.Headers.ETag!.Tag);

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal(created.Headers.ETag, read.Headers.ETag);
        Assert.Equal(HttpStatusCode.PreconditionRequired, noVersion.StatusCode);
        Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);
        Assert.Equal(900m, (await patched.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("amount").GetDecimal());
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(location)).StatusCode);
    }

    [Fact]
    public async Task Lists_with_filters_and_rejects_an_outflow_bigger_than_the_pool()
    {
        var (client, budget) = await OwnBudget();
        var entries = new Uri($"/api/budgets/{budget}/pool-entries", UriKind.Relative);
        await client.PostAsJsonAsync(entries, new { date = "2026-12-01", description = "Salario", amount = 50 });

        var tooMuch = await client.PostAsJsonAsync(entries, new { date = "2026-12-02", description = "Préstamo", amount = -80 });
        var list = await client.GetFromJsonAsync<JsonElement>(new Uri($"/api/budgets/{budget}/pool-entries?direction=in&from=2026-12-01&page=1&pageSize=10", UriKind.Relative));
        var badFilter = await client.GetAsync(new Uri($"/api/budgets/{budget}/pool-entries?pageSize=500", UriKind.Relative));

        await ProblemAssert.Is(tooMuch, HttpStatusCode.BadRequest, "Pool for 2026-12 would be -$30.00");
        Assert.Equal((1, 50m), (list.GetProperty("totalCount").GetInt32(), list.GetProperty("totalIn").GetDecimal()));
        await ProblemAssert.Is(badFilter, HttpStatusCode.BadRequest, "Page size must be between 1 and 200");
    }

    public void Dispose() => _api.Dispose();

    private static async Task<HttpResponseMessage> Send(HttpClient client, HttpMethod method, Uri uri, string ifMatch, object? body = null)
    {
        using var request = new HttpRequestMessage(method, uri) { Content = body is null ? null : JsonContent.Create(body) };
        request.Headers.TryAddWithoutValidation("If-Match", ifMatch);
        return await client.SendAsync(request);
    }

    private async Task<(HttpClient Client, int Budget)> OwnBudget()
    {
        var me = await TestUsers.Create(sql);
        return (await _api.CreateClient(sql, me), await TestBudgets.Create(sql, me, "Casa"));
    }
}
