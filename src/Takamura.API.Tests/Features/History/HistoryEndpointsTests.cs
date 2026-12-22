using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Takamura.Application.Tests;

namespace Takamura.API.Tests.Features.History;

// UC-041 over HTTP.
[Collection(SqlServerTests.Name)]
public sealed class HistoryEndpointsTests(SqlServerFixture sql) : IDisposable
{
    private readonly TakamuraApi _api = new(sql.ConnectionString);

    [Fact]
    public async Task A_rename_over_HTTP_shows_in_the_history_with_who_and_what()
    {
        var me = await TestUsers.Create(sql, "Zoe");
        var budget = await TestBudgets.Create(sql, me, "Casa");
        var client = await _api.CreateClient(sql, me);
        var budgetUri = new Uri($"/api/budgets/{budget}", UriKind.Relative);
        var version = (await client.GetAsync(budgetUri)).Headers.ETag!.Tag;
        await client.Send(HttpMethod.Patch, budgetUri, version, new { title = "Hogar" });

        var history = await client.GetFromJsonAsync<JsonElement>(new Uri($"/api/budgets/{budget}/history?entity=Budget&pageSize=1", UriKind.Relative));
        var bad = await client.GetAsync(new Uri($"/api/budgets/{budget}/history?entityId=1", UriKind.Relative));

        var item = Assert.Single(history.GetProperty("items").EnumerateArray());
        Assert.Equal(("Updated", "Zoe", budget, 2), (item.GetProperty("action").GetString(), item.GetProperty("user").GetProperty("displayName").GetString(), item.GetProperty("entityId").GetInt32(), history.GetProperty("totalCount").GetInt32()));
        Assert.Equal(["Casa", "Hogar"], item.GetProperty("changes").GetProperty("title").EnumerateArray().Select(v => v.GetString()));
        await ProblemAssert.Is(bad, HttpStatusCode.BadRequest, "Entity is required when entity id is given");
    }

    public void Dispose() => _api.Dispose();
}
