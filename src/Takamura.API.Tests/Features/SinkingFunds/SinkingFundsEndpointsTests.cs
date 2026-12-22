using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Takamura.Application.Features.Categories;
using Takamura.Application.Tests;

namespace Takamura.API.Tests.Features.SinkingFunds;

// UC-034 to UC-037 over HTTP. The API uses the real date (December 2026 when written), so every month here is on or before it.
[Collection(SqlServerTests.Name)]
public sealed class SinkingFundsEndpointsTests(SqlServerFixture sql) : IDisposable
{
    private readonly TakamuraApi _api = new(sql.ConnectionString);

    [Fact]
    public async Task Sets_a_target_reads_its_progress_closes_the_cycle_and_deletes_the_next_one()
    {
        var (budget, seguro, _, client) = await Arrange();
        var uri = new Uri($"/api/sinking-funds/{seguro}", UriKind.Relative);

        var created = await client.PutAsJsonAsync(uri, new { targetAmount = 1200m, dueYear = 2026, dueMonth = 1, recurrence = "Yearly", startYear = 2026, startMonth = 1 });
        var read = await client.GetAsync(uri);
        var progress = await client.GetFromJsonAsync<JsonElement>(new Uri($"/api/budgets/{budget}/sinking-funds?year=2026&month=1", UriKind.Relative));
        var closed = await client.Send(HttpMethod.Post, new Uri($"/api/sinking-funds/{seguro}/close-cycle", UriKind.Relative), created.Headers.ETag!.Tag, new { paidYear = 2026, paidMonth = 1 });
        var next = (await closed.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("next");
        var unversioned = await client.PutAsJsonAsync(uri, new { targetAmount = 900m, dueYear = 2027, dueMonth = 1, recurrence = "None" });
        var deleted = await client.Send(HttpMethod.Delete, uri, $"\"{next.GetProperty("rowVersion").GetString()}\"");

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal(uri, created.Headers.Location);
        var target = await created.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(("Yearly", "Seguro del carro"), (target.GetProperty("recurrence").GetString(), target.GetProperty("subCategory").GetString()));
        Assert.Equal(created.Headers.ETag, read.Headers.ETag);
        var fund = progress.GetProperty("funds")[0];
        Assert.Equal(("Behind", 1200m), (fund.GetProperty("status").GetString(), progress.GetProperty("totals").GetProperty("targetAmount").GetDecimal()));
        Assert.Equal(HttpStatusCode.OK, closed.StatusCode);
        Assert.Equal((2027, 1, 2026, 2), (next.GetProperty("dueYear").GetInt32(), next.GetProperty("dueMonth").GetInt32(), next.GetProperty("startYear").GetInt32(), next.GetProperty("startMonth").GetInt32()));
        await ProblemAssert.Is(unversioned, (HttpStatusCode)428, "If-Match is required");
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        await ProblemAssert.Is(await client.GetAsync(uri), HttpStatusCode.NotFound, "Sinking-fund target does not exist");
    }

    [Fact]
    public async Task Refuses_an_envelope_that_is_not_a_fund_and_hides_funds_from_strangers()
    {
        var (budget, seguro, luz, client) = await Arrange();
        var stranger = await _api.CreateClient(sql, await TestUsers.Create(sql));

        var regular = await client.PutAsJsonAsync(new Uri($"/api/sinking-funds/{luz}", UriKind.Relative), new { targetAmount = 50m, dueYear = 2026, dueMonth = 12, recurrence = "None" });

        await ProblemAssert.Is(regular, HttpStatusCode.BadRequest, "Luz is not a sinking fund");
        await ProblemAssert.Is(await stranger.GetAsync(new Uri($"/api/sinking-funds/{seguro}", UriKind.Relative)), HttpStatusCode.NotFound, "SubCategory does not exist");
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync(new Uri($"/api/budgets/{budget}/sinking-funds", UriKind.Relative))).StatusCode);
    }

    public void Dispose() => _api.Dispose();

    private async Task<(int Budget, int Seguro, int Luz, HttpClient Client)> Arrange()
    {
        var me = await TestUsers.Create(sql);
        var budget = await TestBudgets.Create(sql, me, "Casa");
        var (_, subs) = await TestCategories.Create(sql, me, budget, "Gastos", 1, ("Seguro del carro", SubCategoryType.SinkingFund), ("Luz", SubCategoryType.Regular));
        await TestMoney.Month(sql, me, budget, 2026, 1, (subs[0], 100m));
        return (budget, subs[0], subs[1], await _api.CreateClient(sql, me));
    }
}
