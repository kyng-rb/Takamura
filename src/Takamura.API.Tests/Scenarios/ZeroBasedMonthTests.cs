using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Takamura.Application.Features.Categories;
using Takamura.Application.Tests;

namespace Takamura.API.Tests.Scenarios;

// Build order step 4, end to end over HTTP: payday fills the pool, the month takes part of it, every dollar gets a job,
// a bill overspends an envelope, a reassignment covers it, and the month closes (README Rules 1–3, DEC-012, DEC-013, DEC-020).
[Collection(SqlServerTests.Name)]
public sealed class ZeroBasedMonthTests(SqlServerFixture sql) : IDisposable
{
    private readonly TakamuraApi _api = new(sql.ConnectionString);

    [Fact]
    public async Task A_month_from_payday_to_closed()
    {
        var me = await TestUsers.Create(sql);
        var budget = await TestBudgets.Create(sql, me, "Casa");
        var (_, subs) = await TestCategories.Create(sql, me, budget, "Casa", 1, ("Comida", SubCategoryType.Regular), ("Luz", SubCategoryType.Regular), ("Ahorro", SubCategoryType.Saving));
        var (comida, luz, ahorro) = (subs[0], subs[1], subs[2]);
        var client = await _api.CreateClient(sql, me);
        Uri Route(string path) => new($"/api/budgets/{budget}/{path}", UriKind.Relative);

        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync(Route("pool-entries"), new { date = "2026-12-01", description = "Salario", amount = 1500 })).StatusCode);
        var month = await client.PutAsJsonAsync(Route("months"), new { year = 2026, month = 12, amount = 1200 });
        var assign = await client.PutAsJsonAsync(Route("allocations"), new
        {
            year = 2026, month = 12, allocations = new object[] { new { subCategoryId = comida, amount = 300 }, new { subCategoryId = luz, amount = 100 }, new { subCategoryId = ahorro, amount = 800 } },
        });
        var bill = await client.PostAsJsonAsync(Route("bills"), new
        {
            date = "2026-12-10", merchant = "La Colonia", description = "Compras", lines = new[] { new { subCategoryId = comida, amount = 320 } },
        });
        var allocations = (await assign.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("allocations");
        var cover = await client.PutAsJsonAsync(Route("allocations"), new
        {
            year = 2026, month = 12, allocations = new object[]
            {
                new { subCategoryId = comida, amount = 320, rowVersion = allocations[0].GetProperty("rowVersion").GetString() },
                new { subCategoryId = ahorro, amount = 780, rowVersion = allocations[2].GetProperty("rowVersion").GetString() },
            },
        });
        var monthId = (await month.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("monthBudgetId").GetInt32();
        var overview = await client.GetFromJsonAsync<JsonElement>(Route("months?year=2026&month=12"));
        var closed = await client.Send(HttpMethod.Post, new Uri($"/api/months/{monthId}/close", UriKind.Relative), $"\"{overview.GetProperty("month").GetProperty("rowVersion").GetString()}\"");
        var balances = await client.GetFromJsonAsync<JsonElement>(Route("balances?year=2026&month=12"));
        var cash = await client.GetFromJsonAsync<JsonElement>(Route("cash-balance?year=2026&month=12"));
        var yearToDate = await client.GetFromJsonAsync<JsonElement>(Route("year-to-date?year=2026"));
        var future = await client.GetAsync(Route("cash-balance?year=2100&month=1"));

        Assert.Equal("Comida is overspent by $20.00 in 2026-12", (await bill.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("warnings")[0].GetString());
        Assert.Equal(0m, (await cover.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("leftToAssign").GetDecimal());
        Assert.Equal(HttpStatusCode.OK, closed.StatusCode);
        Assert.Equal("Closed", (await closed.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("state").GetString());
        var december = balances.GetProperty("months")[0];
        Assert.Equal((1200m, 320m, 880m), (december.GetProperty("totals").GetProperty("assigned").GetDecimal(), december.GetProperty("totals").GetProperty("spent").GetDecimal(), december.GetProperty("totals").GetProperty("available").GetDecimal()));
        Assert.Equal(0m, december.GetProperty("categories")[0].GetProperty("subCategories")[0].GetProperty("available").GetDecimal());

        // Conservation (catalog §4.4): pool + left to assign + envelopes = money in − money spent (UC-044).
        Assert.Equal((300m, 0m, 880m, 1500m - 320m), (cash.GetProperty("pool").GetDecimal(), cash.GetProperty("unassigned").GetDecimal(), cash.GetProperty("regular").GetDecimal() + cash.GetProperty("saving").GetDecimal(), cash.GetProperty("total").GetDecimal()));
        Assert.Equal((12, 1200m, 320m), (yearToDate.GetProperty("throughMonth").GetInt32(), yearToDate.GetProperty("totals").GetProperty("assignedYtd").GetDecimal(), yearToDate.GetProperty("totals").GetProperty("spentYtd").GetDecimal()));
        await ProblemAssert.Is(future, HttpStatusCode.BadRequest, "Month must not be in the future");
    }

    public void Dispose() => _api.Dispose();
}
