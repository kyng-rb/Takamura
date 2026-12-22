using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Takamura.Application.Features.Categories;
using Takamura.Application.Tests;

namespace Takamura.API.Tests.Features.Bills;

// UC-025, UC-029 over HTTP.
[Collection(SqlServerTests.Name)]
public sealed class BillsEndpointsTests(SqlServerFixture sql) : IDisposable
{
    private readonly TakamuraApi _api = new(sql.ConnectionString);

    [Fact]
    public async Task Records_a_bill_and_reads_it_in_the_list_the_detail_and_the_merchants()
    {
        var me = await TestUsers.Create(sql);
        var budget = await TestBudgets.Create(sql, me, "Casa");
        var (_, subs) = await TestCategories.Create(sql, me, budget, "Casa", 1, ("Comida", SubCategoryType.Regular));
        var client = await _api.CreateClient(sql, me);

        var created = await client.PostAsJsonAsync(new Uri($"/api/budgets/{budget}/bills", UriKind.Relative), new
        {
            date = "2026-12-15", merchant = "La Colonia", description = "Compras", lines = new[] { new { subCategoryId = subs[0], amount = 18.5m, description = "Leche", quantity = 2m } },
        });
        var detail = await client.GetAsync(created.Headers.Location!);
        var list = await client.GetFromJsonAsync<JsonElement>(new Uri($"/api/budgets/{budget}/bills?search=leche", UriKind.Relative));
        var merchants = await client.GetFromJsonAsync<JsonElement>(new Uri($"/api/budgets/{budget}/merchants?search=colo", UriKind.Relative));
        var invalid = await client.PostAsJsonAsync(new Uri($"/api/budgets/{budget}/bills", UriKind.Relative), new { date = "2026-12-15", merchant = "X", description = "Y", lines = Array.Empty<object>() });

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var body = await created.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(("USD", 18.5m, "Comida is overspent by $18.50 in 2026-12"), (body.GetProperty("currency").GetString(), body.GetProperty("total").GetDecimal(), body.GetProperty("warnings")[0].GetString()));
        Assert.Equal(created.Headers.ETag, detail.Headers.ETag);
        Assert.Equal(18.5m, list.GetProperty("spent").GetDecimal());
        Assert.Equal("La Colonia", merchants.GetProperty("items")[0].GetProperty("merchant").GetString());
        await ProblemAssert.Is(invalid, HttpStatusCode.BadRequest, "A bill needs at least 1 line");
    }

    public void Dispose() => _api.Dispose();
}
