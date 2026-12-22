using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Takamura.Application.Features.Categories;
using Takamura.Application.Tests;

namespace Takamura.API.Tests.Features.Balances;

// UC-039 over HTTP.
[Collection(SqlServerTests.Name)]
public sealed class MonthlySpendingEndpointTests(SqlServerFixture sql) : IDisposable
{
    private readonly TakamuraApi _api = new(sql.ConnectionString);

    [Fact]
    public async Task Compares_months_by_type_with_the_type_as_the_group_id()
    {
        var me = await TestUsers.Create(sql);
        var budget = await TestBudgets.Create(sql, me, "Casa");
        var (_, subs) = await TestCategories.Create(sql, me, budget, "Casa", 1, ("Luz", SubCategoryType.Regular));
        await TestMoney.Month(sql, me, budget, 2026, 11, (subs[0], 80m));
        await TestMoney.Bill(sql, me, budget, "2026-11-20", (subs[0], 70m));
        var client = await _api.CreateClient(sql, me);

        var report = await client.GetFromJsonAsync<JsonElement>(new Uri($"/api/budgets/{budget}/monthly-spending?fromYear=2026&fromMonth=11&toYear=2026&toMonth=12&groupBy=type", UriKind.Relative));
        var bad = await client.GetAsync(new Uri($"/api/budgets/{budget}/monthly-spending?groupBy=day", UriKind.Relative));

        var row = Assert.Single(report.GetProperty("rows").EnumerateArray());
        Assert.Equal(("Regular", 80m, 70m, 35m), (row.GetProperty("group").GetProperty("id").GetString(), row.GetProperty("cells")[0].GetProperty("assigned").GetDecimal(), row.GetProperty("cells")[0].GetProperty("spent").GetDecimal(), row.GetProperty("averageSpent").GetDecimal()));
        Assert.Equal(80m, report.GetProperty("totals")[0].GetProperty("poolIn").GetDecimal());
        await ProblemAssert.Is(bad, HttpStatusCode.BadRequest, "Group by must be one of: category, subcategory, type");
    }

    public void Dispose() => _api.Dispose();
}
