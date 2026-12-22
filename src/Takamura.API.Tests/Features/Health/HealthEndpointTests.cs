using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Takamura.Application.Features.Categories;
using Takamura.Application.Tests;

namespace Takamura.API.Tests.Features.Health;

// UC-038 over HTTP.
[Collection(SqlServerTests.Name)]
public sealed class HealthEndpointTests(SqlServerFixture sql) : IDisposable
{
    private readonly TakamuraApi _api = new(sql.ConnectionString);

    [Fact]
    public async Task Answers_every_check_with_its_code_and_refuses_half_a_month()
    {
        var (me, budget) = await TestServices.OwnBudget(sql);
        var (_, subs) = await TestCategories.Create(sql, me, budget, "Hogar", 1, ("Agua", SubCategoryType.Regular));
        await TestMoney.Month(sql, me, budget, 2026, 10, (subs[0], 20m));
        await TestMoney.Bill(sql, me, budget, "2026-10-12", (subs[0], 25m));
        var client = await _api.CreateClient(sql, me);

        var health = await client.GetFromJsonAsync<JsonElement>(new Uri($"/api/budgets/{budget}/health?year=2026&month=10", UriKind.Relative));
        var half = await client.GetAsync(new Uri($"/api/budgets/{budget}/health?year=2026", UriKind.Relative));

        Assert.False(health.GetProperty("ok").GetBoolean());
        Assert.Equal(
            ["MonthClosed", "NoOverspending", "SinkingFundsOnTrack", "PaidFromFund", "SchedulesHealthy", "NoStaleRates"],
            health.GetProperty("checks").EnumerateArray().Select(c => c.GetProperty("code").GetString()));
        Assert.Equal(5m, health.GetProperty("checks")[1].GetProperty("items")[0].GetProperty("amount").GetDecimal());
        await ProblemAssert.Is(half, HttpStatusCode.BadRequest, "Year and month go together");
    }

    public void Dispose() => _api.Dispose();
}
