using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Takamura.Application.Features.Categories;
using Takamura.Application.Tests;

namespace Takamura.API.Tests.Features.Allocations;

// UC-019, UC-024, UC-020 over HTTP.
[Collection(SqlServerTests.Name)]
public sealed class AllocationsEndpointsTests(SqlServerFixture sql) : IDisposable
{
    private readonly TakamuraApi _api = new(sql.ConnectionString);

    [Fact]
    public async Task Copies_a_month_into_the_next_one_once()
    {
        var me = await TestUsers.Create(sql);
        var budget = await TestBudgets.Create(sql, me, "Casa");
        var (_, subs) = await TestCategories.Create(sql, me, budget, "Casa", 1, ("Luz", SubCategoryType.Regular));
        await TestMoney.Month(sql, me, budget, 2026, 11, (subs[0], 80m));
        await TestMoney.PoolEntry(sql, me, budget, "2026-12-01", 100m);
        var client = await _api.CreateClient(sql, me);
        var uri = new Uri($"/api/budgets/{budget}/copy-allocations", UriKind.Relative);
        var body = new { fromYear = 2026, fromMonth = 11, toYear = 2026, toMonth = 12, sinkingFunds = "copy" };

        var copied = await (await client.PostAsJsonAsync(uri, body)).Content.ReadFromJsonAsync<JsonElement>();
        var again = await (await client.PostAsJsonAsync(uri, body)).Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal((80m, 80m), (copied.GetProperty("created")[0].GetProperty("amount").GetDecimal(), copied.GetProperty("monthBudget").GetDecimal()));
        Assert.Equal("AlreadyAllocated", again.GetProperty("skipped")[0].GetProperty("reason").GetString());
    }

    [Fact]
    public async Task Assigns_lists_reads_and_deletes_allocations()
    {
        var me = await TestUsers.Create(sql);
        var budget = await TestBudgets.Create(sql, me, "Casa");
        var (_, subs) = await TestCategories.Create(sql, me, budget, "Casa", 1, ("Luz", SubCategoryType.Regular), ("Ahorro", SubCategoryType.Saving));
        await TestMoney.PoolEntry(sql, me, budget, "2026-12-01", 1000m);
        await TestMoney.MonthBudget(sql, me, budget, 2027, 1, 500m);
        var client = await _api.CreateClient(sql, me);
        var allocations = new Uri($"/api/budgets/{budget}/allocations", UriKind.Relative);

        var assigned = await client.PutAsJsonAsync(allocations, new { year = 2027, month = 1, allocations = new object[] { new { subCategoryId = subs[0], amount = 100 }, new { subCategoryId = subs[1], amount = 200 } } });
        var over = await client.PutAsJsonAsync(allocations, new { year = 2027, month = 1, allocations = new[] { new { subCategoryId = subs[0], amount = 0 } } });
        var list = await client.GetFromJsonAsync<JsonElement>(new Uri($"/api/budgets/{budget}/allocations?year=2027&month=1&includeEmpty=true", UriKind.Relative));
        var id = list.GetProperty("allocations")[0].GetProperty("id").GetInt32();
        var one = await client.GetAsync(new Uri($"/api/allocations/{id}", UriKind.Relative));
        var deleted = await client.Send(HttpMethod.Delete, new Uri($"/api/allocations/{id}", UriKind.Relative), one.Headers.ETag!.Tag);

        Assert.Equal(HttpStatusCode.OK, assigned.StatusCode);
        Assert.Equal(200m, (await assigned.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("leftToAssign").GetDecimal());
        Assert.Equal(HttpStatusCode.PreconditionRequired, over.StatusCode);
        Assert.Equal(("Saving", 200m), (list.GetProperty("allocations")[1].GetProperty("type").GetString(), list.GetProperty("leftToAssign").GetDecimal()));
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
    }

    [Fact]
    public async Task A_list_without_year_is_400()
    {
        var me = await TestUsers.Create(sql);
        var budget = await TestBudgets.Create(sql, me, "Casa");

        await ProblemAssert.Is(await (await _api.CreateClient(sql, me)).GetAsync(new Uri($"/api/budgets/{budget}/allocations", UriKind.Relative)), HttpStatusCode.BadRequest, "Year is required");
    }

    public void Dispose() => _api.Dispose();
}
