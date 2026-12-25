using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Tests;

namespace Takamura.API.Tests.Features.Budgets;

// UC-013 and UC-014 over HTTP: status codes, Location, ETag and problem details (NFR-API-02, NFR-API-03, C10).
[Collection(SqlServerTests.Name)]
public sealed class BudgetsEndpointsTests(SqlServerFixture sql) : IDisposable
{
    private static readonly Uri Budgets = new("/api/budgets", UriKind.Relative);
    private readonly TakamuraApi _api = new(sql.ConnectionString);

    [Fact]
    public async Task Creating_a_budget_is_201_with_its_location_and_etag()
    {
        var client = await SignedIn();

        var response = await client.PostAsJsonAsync(Budgets, new { title = "Casa 2027" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var budget = await response.Content.ReadFromJsonAsync<JsonElement>();
        var id = budget.GetProperty("id").GetInt32();
        Assert.Equal($"/api/budgets/{id}", response.Headers.Location?.OriginalString);
        Assert.Equal($"\"{budget.GetProperty("rowVersion").GetString()}\"", response.Headers.ETag?.Tag);
        Assert.Equal(("Casa 2027", "Owner", false), (budget.GetProperty("title").GetString(), budget.GetProperty("role").GetString(), budget.GetProperty("archived").GetBoolean()));
    }

    [Fact]
    public async Task An_invalid_budget_is_400_problem_details()
    {
        var client = await SignedIn();

        var response = await client.PostAsJsonAsync(Budgets, new { title = " " });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Title is required", (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("detail").GetString());
    }

    [Fact]
    public async Task The_created_budget_is_listed_and_read_back_with_its_etag()
    {
        var client = await SignedIn();
        var created = await (await client.PostAsJsonAsync(Budgets, new { title = "Casa" })).Content.ReadFromJsonAsync<JsonElement>();
        var id = created.GetProperty("id").GetInt32();

        var list = await client.GetFromJsonAsync<JsonElement>(Budgets);
        var read = await client.GetAsync(new Uri($"/api/budgets/{id}", UriKind.Relative));

        var listed = Assert.Single(list.EnumerateArray());
        Assert.Equal((id, "Ana"), (listed.GetProperty("id").GetInt32(), listed.GetProperty("ownerDisplayName").GetString()));
        Assert.Equal(HttpStatusCode.OK, read.StatusCode);
        Assert.Equal(created.GetProperty("rowVersion").GetString(), (await read.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("rowVersion").GetString());
        Assert.Equal(created.GetProperty("rowVersion").GetString(), read.Headers.ETag?.Tag.Trim('"'));
    }

    [Theory]
    [InlineData(null, 2)]
    [InlineData(0, 0)]
    [InlineData(7, 7)]
    public async Task A_budget_is_created_with_the_healthy_range_sent_or_2(int? sent, int expected)
    {
        var client = await SignedIn();

        var created = await (await client.PostAsJsonAsync(Budgets, new { title = "Casa", healthyRangePercent = sent })).Content.ReadFromJsonAsync<JsonElement>();
        var read = await client.GetFromJsonAsync<JsonElement>(new Uri($"/api/budgets/{created.GetProperty("id").GetInt32()}", UriKind.Relative));

        Assert.Equal((expected, expected), (created.GetProperty("healthyRangePercent").GetInt32(), read.GetProperty("healthyRangePercent").GetInt32()));
    }

    [Fact]
    public async Task A_budget_is_not_created_with_a_healthy_range_out_of_bounds()
    {
        var client = await SignedIn();

        var response = await client.PostAsJsonAsync(Budgets, new { title = "Casa", healthyRangePercent = 101 });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Healthy range must be between 0 and 100", (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("detail").GetString());
    }

    [Fact]
    public async Task The_healthy_range_is_changed_and_read_back()
    {
        var client = await SignedIn();
        var created = await (await client.PostAsJsonAsync(Budgets, new { title = "Casa" })).Content.ReadFromJsonAsync<JsonElement>();
        var budget = new Uri($"/api/budgets/{created.GetProperty("id").GetInt32()}", UriKind.Relative);
        using var request = new HttpRequestMessage(HttpMethod.Patch, budget) { Content = JsonContent.Create(new { healthyRangePercent = 5 }) };
        request.Headers.TryAddWithoutValidation("If-Match", $"\"{created.GetProperty("rowVersion").GetString()}\"");

        var before = await client.GetFromJsonAsync<JsonElement>(budget);
        var response = await client.SendAsync(request);
        var after = await client.GetFromJsonAsync<JsonElement>(budget);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal((2, 5), (before.GetProperty("healthyRangePercent").GetInt32(), after.GetProperty("healthyRangePercent").GetInt32()));
    }

    [Fact]
    public async Task Archived_budgets_are_listed_only_when_asked_for()
    {
        var me = await TestUsers.Create(sql);
        var archived = await TestBudgets.Create(sql, me, "2027");
        await TestBudgets.Archive(sql, archived);
        var client = await SignedIn(me);

        var hidden = await client.GetFromJsonAsync<JsonElement>(Budgets);
        var shown = await client.GetFromJsonAsync<JsonElement>(new Uri("/api/budgets?includeArchived=true", UriKind.Relative));

        Assert.Empty(hidden.EnumerateArray());
        Assert.Equal(archived, Assert.Single(shown.EnumerateArray()).GetProperty("id").GetInt32());
    }

    [Fact]
    public async Task Someone_elses_budget_is_404()
    {
        var budget = await TestBudgets.Create(sql, await TestUsers.Create(sql), "Ajeno");
        var client = await SignedIn();

        var response = await client.GetAsync(new Uri($"/api/budgets/{budget}", UriKind.Relative));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("Budget does not exist", (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("detail").GetString());
    }

    [Fact]
    public async Task The_owner_renames_archives_and_then_deletes_a_budget()
    {
        var me = await TestUsers.Create(sql);
        var budget = await TestBudgets.Create(sql, me, "Casa");
        var client = await SignedIn(me);
        var uri = new Uri($"/api/budgets/{budget}", UriKind.Relative);

        var early = await client.Send(HttpMethod.Delete, uri, $"\"{await TestMoney.Version<Budget>(sql, budget)}\"");
        var archived = await client.Send(HttpMethod.Patch, uri, $"\"{await TestMoney.Version<Budget>(sql, budget)}\"", new { title = "Casa vieja", archived = true });
        var deleted = await client.Send(HttpMethod.Delete, uri, archived.Headers.ETag!.Tag);

        await ProblemAssert.Is(early, HttpStatusCode.BadRequest, "Archive the budget before deleting it");
        var body = await archived.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(("Casa vieja", true), (body.GetProperty("title").GetString(), body.GetProperty("archived").GetBoolean()));
        await ProblemAssert.Gone(deleted, client, uri);
    }

    public void Dispose() => _api.Dispose();

    private async Task<HttpClient> SignedIn(int? userId = null) =>
        await _api.CreateClient(sql, userId ?? await TestUsers.Create(sql, displayName: "Ana"));
}
