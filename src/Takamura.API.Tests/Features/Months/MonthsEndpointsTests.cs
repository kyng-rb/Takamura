using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Takamura.Application.Tests;

namespace Takamura.API.Tests.Features.Months;

// UC-022, UC-042, UC-043 over HTTP.
[Collection(SqlServerTests.Name)]
public sealed class MonthsEndpointsTests(SqlServerFixture sql) : IDisposable
{
    private readonly TakamuraApi _api = new(sql.ConnectionString);

    [Fact]
    public async Task Sets_replaces_closes_and_deletes_a_month_budget()
    {
        var me = await TestUsers.Create(sql);
        var budget = await TestBudgets.Create(sql, me, "Casa");
        await TestMoney.PoolEntry(sql, me, budget, "2026-12-01", 1000m);
        var client = await _api.CreateClient(sql, me);
        var months = new Uri($"/api/budgets/{budget}/months", UriKind.Relative);

        var created = await client.PutAsJsonAsync(months, new { year = 2027, month = 1, amount = 800 });
        var noVersion = await client.PutAsJsonAsync(months, new { year = 2027, month = 1, amount = 700 });
        var replaced = await client.Send(HttpMethod.Put, months, created.Headers.ETag!.Tag, new { year = 2027, month = 1, amount = 700 });
        var id = (await replaced.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("monthBudgetId").GetInt32();
        var close = await client.Send(HttpMethod.Post, new Uri($"/api/months/{id}/close", UriKind.Relative), replaced.Headers.ETag!.Tag);
        var reopen = await client.Send(HttpMethod.Post, new Uri($"/api/months/{id}/reopen", UriKind.Relative), "\"1\"");
        var deleted = await client.Send(HttpMethod.Delete, new Uri($"/api/months/{id}", UriKind.Relative), replaced.Headers.ETag!.Tag);
        var january = await client.GetFromJsonAsync<JsonElement>(new Uri($"/api/budgets/{budget}/months?year=2027&month=1", UriKind.Relative));

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal($"/api/budgets/{budget}/months?year=2027&month=1", created.Headers.Location?.OriginalString);
        Assert.Equal(HttpStatusCode.PreconditionRequired, noVersion.StatusCode);
        Assert.Equal(HttpStatusCode.OK, replaced.StatusCode);
        await ProblemAssert.Is(close, HttpStatusCode.BadRequest, "2027-01 can't be closed: $700.00 of its budget is still unassigned");
        Assert.Equal(HttpStatusCode.PreconditionFailed, reopen.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal(("NotSet", 1000m), (january.GetProperty("month").GetProperty("state").GetString(), january.GetProperty("pool").GetProperty("balance").GetDecimal()));
    }

    [Fact]
    public async Task A_partial_month_is_400()
    {
        var me = await TestUsers.Create(sql);
        var budget = await TestBudgets.Create(sql, me, "Casa");

        var response = await (await _api.CreateClient(sql, me)).GetAsync(new Uri($"/api/budgets/{budget}/months?year=2027", UriKind.Relative));

        await ProblemAssert.Is(response, HttpStatusCode.BadRequest, "Year and month go together");
    }

    public void Dispose() => _api.Dispose();
}
