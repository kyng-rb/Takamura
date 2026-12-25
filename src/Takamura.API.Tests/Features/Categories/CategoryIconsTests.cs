using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Takamura.Application.Tests;

namespace Takamura.API.Tests.Features.Categories;

// DEC-023 (UC-009, UC-010, UC-011, UC-013): the icon a client shows next to a category or subcategory, kept as its key.
[Collection(SqlServerTests.Name)]
public sealed class CategoryIconsTests(SqlServerFixture sql) : IDisposable
{
    private const string Invalid = "Icon must be lowercase letters, digits and single hyphens, like shopping-cart";

    private readonly TakamuraApi _api = new(sql.ConnectionString);

    [Fact]
    public async Task Icons_are_kept_from_creation_and_shown_in_the_tree()
    {
        var (client, budget) = await Arrange();

        var created = await Create(client, budget);
        var added = await Read(await client.PostAsJsonAsync(Uri($"categories/{Id(created)}/subcategories"), new { description = "Agua", icon = "drop" }));

        Assert.Equal(["lightning", null], created.GetProperty("subCategories").EnumerateArray().Select(Icon));
        Assert.Equal("drop", Icon(added));
        var category = Assert.Single(await Tree(client, budget));
        Assert.Equal("house", Icon(category));
        Assert.Equal(["lightning", null, "drop"], category.GetProperty("subCategories").EnumerateArray().Select(Icon));
    }

    [Fact]
    public async Task An_icon_changes_when_sent_stays_when_left_out_and_goes_when_empty()
    {
        var (client, _, category, envelope) = await ArrangeCategory();

        foreach (var (route, row, first) in new[] { ("categories", category, "house"), ("subcategories", envelope, "lightning") })
        {
            var renamed = await Patch(client, route, row, new { description = "Otro" });
            var changed = await Patch(client, route, renamed, new { icon = " Shopping-Cart " });
            var cleared = await Patch(client, route, changed, new { icon = "" });

            Assert.Equal((first, "shopping-cart", null), (Icon(renamed), Icon(changed), Icon(cleared)));
        }
    }

    [Fact]
    public async Task An_icon_that_is_not_a_key_is_400_everywhere_it_is_sent()
    {
        var (client, budget, category, envelope) = await ArrangeCategory();
        var bad = new { description = "Nueva", icon = "<svg>" };

        await ProblemAssert.Is(await client.PostAsJsonAsync(Uri($"budgets/{budget}/categories"), new { bad.description, bad.icon, subCategories = new[] { new { description = "X" } } }), HttpStatusCode.BadRequest, Invalid);
        await ProblemAssert.Is(await client.PostAsJsonAsync(Uri($"budgets/{budget}/categories"), new { bad.description, subCategories = new[] { bad } }), HttpStatusCode.BadRequest, Invalid);
        await ProblemAssert.Is(await client.PostAsJsonAsync(Uri($"categories/{Id(category)}/subcategories"), bad), HttpStatusCode.BadRequest, Invalid);
        await ProblemAssert.Is(await Send(client, "categories", category, bad), HttpStatusCode.BadRequest, Invalid);
        await ProblemAssert.Is(await Send(client, "subcategories", envelope, bad), HttpStatusCode.BadRequest, Invalid);
    }

    [Fact]
    public async Task An_icon_has_at_most_50_characters()
    {
        var (client, budget) = await Arrange();
        var category = await Create(client, budget);
        var longest = new string('a', 50);

        var added = await Read(await client.PostAsJsonAsync(Uri($"categories/{Id(category)}/subcategories"), new { description = "Agua", icon = longest }));

        Assert.Equal(longest, Icon(added));
        await ProblemAssert.Is(
            await client.PostAsJsonAsync(Uri($"categories/{Id(category)}/subcategories"), new { description = "Otra", icon = longest + "a" }), HttpStatusCode.BadRequest, "Icon must be at most 50 characters");
    }

    [Fact]
    public async Task Copying_categories_to_a_new_budget_copies_their_icons()
    {
        var (client, budget) = await Arrange();
        await Create(client, budget);

        var copy = await Read(await client.PostAsJsonAsync(Uri("budgets"), new { title = "Copia", copyCategoriesFromBudgetId = budget }));

        var category = Assert.Single(await Tree(client, Id(copy)));
        Assert.Equal("house", Icon(category));
        Assert.Equal(["lightning", null], category.GetProperty("subCategories").EnumerateArray().Select(Icon));
    }

    public void Dispose() => _api.Dispose();

    private static Uri Uri(string path) => new($"/api/{path}", UriKind.Relative);

    private static int Id(JsonElement row) => row.GetProperty("id").GetInt32();

    private static string? Icon(JsonElement row) => row.GetProperty("icon").GetString();

    private static async Task<JsonElement> Read(HttpResponseMessage response) =>
        await response.EnsureSuccessStatusCode().Content.ReadFromJsonAsync<JsonElement>();

    private static async Task<JsonElement> Patch(HttpClient client, string route, JsonElement row, object body) => await Read(await Send(client, route, row, body));

    private static Task<HttpResponseMessage> Send(HttpClient client, string route, JsonElement row, object body) =>
        client.Send(HttpMethod.Patch, Uri($"{route}/{Id(row)}"), $"\"{row.GetProperty("rowVersion").GetString()}\"", body);

    private static async Task<JsonElement[]> Tree(HttpClient client, int budget) => (await client.GetFromJsonAsync<JsonElement[]>(Uri($"budgets/{budget}/categories")))!;

    private async Task<(HttpClient Client, int Budget, JsonElement Category, JsonElement Envelope)> ArrangeCategory()
    {
        var (client, budget) = await Arrange();
        await Create(client, budget);
        var category = Assert.Single(await Tree(client, budget));
        return (client, budget, category, category.GetProperty("subCategories")[0]);
    }

    // Casa (house): Luz with an icon, Gas without one.
    private static async Task<JsonElement> Create(HttpClient client, int budget) =>
        await Read(await client.PostAsJsonAsync(Uri($"budgets/{budget}/categories"), new
        {
            description = "Casa",
            icon = "house",
            subCategories = new object[] { new { description = "Luz", icon = "lightning" }, new { description = "Gas" } },
        }));

    private async Task<(HttpClient Client, int Budget)> Arrange()
    {
        var me = await TestUsers.Create(sql);
        return (await _api.CreateClient(sql, me), await TestBudgets.Create(sql, me, "Casa"));
    }
}
