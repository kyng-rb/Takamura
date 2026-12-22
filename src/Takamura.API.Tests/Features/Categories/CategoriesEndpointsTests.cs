using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Features.Categories;
using Takamura.Application.Tests;

namespace Takamura.API.Tests.Features.Categories;

// UC-009, UC-010, UC-012 over HTTP: routes (DEC-019), status codes and problem details.
[Collection(SqlServerTests.Name)]
public sealed class CategoriesEndpointsTests(SqlServerFixture sql) : IDisposable
{
    private readonly TakamuraApi _api = new(sql.ConnectionString);

    [Fact]
    public async Task Creating_a_category_is_201_with_its_subcategories_and_the_tree_as_location()
    {
        var (me, budget) = await OwnBudget();
        var client = await _api.CreateClient(sql, me);

        var response = await client.PostAsJsonAsync(Categories(budget), new
        {
            description = "Ahorros",
            subCategories = new object[] { new { description = "Navidad", type = "SinkingFund" }, new { description = "Emergencias" } },
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal($"/api/budgets/{budget}/categories", response.Headers.Location?.OriginalString);
        var created = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(
            [("Navidad", "SinkingFund"), ("Emergencias", "Regular")],
            created.GetProperty("subCategories").EnumerateArray().Select(s => (s.GetProperty("description").GetString(), s.GetProperty("type").GetString())));
    }

    [Fact]
    public async Task An_invalid_category_is_400()
    {
        var (me, budget) = await OwnBudget();

        var response = await (await _api.CreateClient(sql, me)).PostAsJsonAsync(Categories(budget), new { description = "Casa", subCategories = Array.Empty<object>() });

        await ProblemAssert.Is(response, HttpStatusCode.BadRequest, "A category needs at least 1 subcategory");
    }

    [Fact]
    public async Task A_viewer_gets_403_and_a_stranger_404()
    {
        var (_, budget) = await OwnBudget();
        var viewer = await TestBudgets.Member(sql, budget, BudgetRole.Viewer);
        var body = new { description = "Casa", subCategories = new[] { new { description = "Luz" } } };

        var asViewer = await (await _api.CreateClient(sql, viewer)).PostAsJsonAsync(Categories(budget), body);
        var asStranger = await (await _api.CreateClient(sql, await TestUsers.Create(sql))).PostAsJsonAsync(Categories(budget), body);

        await ProblemAssert.Is(asViewer, HttpStatusCode.Forbidden, "Only editors and owners can change this budget");
        await ProblemAssert.Is(asStranger, HttpStatusCode.NotFound, "Budget does not exist");
    }

    [Fact]
    public async Task Adding_a_subcategory_is_201_and_a_missing_category_404()
    {
        var (me, budget) = await OwnBudget();
        var (category, _) = await TestCategories.Create(sql, me, budget, "Servicios", 1, ("Luz", SubCategoryType.Regular));
        var client = await _api.CreateClient(sql, me);

        var added = await client.PostAsJsonAsync(new Uri($"/api/categories/{category}/subcategories", UriKind.Relative), new { description = "Agua" });
        var missing = await client.PostAsJsonAsync(new Uri($"/api/categories/{int.MaxValue}/subcategories", UriKind.Relative), new { description = "Agua" });

        Assert.Equal(HttpStatusCode.Created, added.StatusCode);
        Assert.Equal("Regular", (await added.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("type").GetString());
        await ProblemAssert.Is(missing, HttpStatusCode.NotFound, "Category does not exist");
    }

    [Fact]
    public async Task The_tree_filters_by_type_and_archived_through_the_query()
    {
        var (me, budget) = await OwnBudget();
        var (_, subs) = await TestCategories.Create(sql, me, budget, "Ahorro", 1, ("Navidad", SubCategoryType.SinkingFund), ("Viejo", SubCategoryType.SinkingFund));
        await TestCategories.ArchiveSubCategory(sql, subs[1]);
        var client = await _api.CreateClient(sql, me);

        var visible = await client.GetFromJsonAsync<JsonElement>(new Uri($"/api/budgets/{budget}/categories?type=sinkingFund", UriKind.Relative));
        var all = await client.GetFromJsonAsync<JsonElement>(new Uri($"/api/budgets/{budget}/categories?includeArchived=true", UriKind.Relative));
        var invalid = await client.GetAsync(new Uri($"/api/budgets/{budget}/categories?type=Income", UriKind.Relative));

        Assert.Equal(1, Assert.Single(visible.EnumerateArray()).GetProperty("subCategories").GetArrayLength());
        Assert.Equal(2, Assert.Single(all.EnumerateArray()).GetProperty("subCategories").GetArrayLength());
        await ProblemAssert.Is(invalid, HttpStatusCode.BadRequest, "Type must be one of: Regular, Saving, SinkingFund");
    }

    [Fact]
    public async Task Changing_and_deleting_go_by_id_with_the_version_read()
    {
        var (me, budget) = await OwnBudget();
        var (category, subs) = await TestCategories.Create(sql, me, budget, "Casa", 1, ("Luz", SubCategoryType.Regular), ("Agua", SubCategoryType.Regular));
        var client = await _api.CreateClient(sql, me);
        var categoryUri = new Uri($"/api/categories/{category}", UriKind.Relative);
        var luzUri = new Uri($"/api/subcategories/{subs[0]}", UriKind.Relative);

        var renamed = await client.Send(HttpMethod.Patch, categoryUri, $"\"{await TestMoney.Version<Category>(sql, category)}\"", new { description = "Hogar" });
        var classified = await client.Send(HttpMethod.Patch, luzUri, $"\"{await TestMoney.Version<SubCategory>(sql, subs[0])}\"", new { type = "Saving", sortOrder = 2 });
        var missing = await client.Send(HttpMethod.Delete, new Uri($"/api/subcategories/{subs[1]}", UriKind.Relative), "\"1\"");
        var deleted = await client.Send(HttpMethod.Delete, luzUri, classified.Headers.ETag!.Tag);
        var gone = await client.Send(HttpMethod.Delete, categoryUri, renamed.Headers.ETag!.Tag);

        Assert.Equal("Hogar", (await renamed.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("description").GetString());
        var luz = await classified.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(("Saving", 2), (luz.GetProperty("type").GetString(), luz.GetProperty("sortOrder").GetInt32()));
        await ProblemAssert.Is(missing, HttpStatusCode.PreconditionFailed, "SubCategory was changed by someone else");
        Assert.Equal((HttpStatusCode.NoContent, HttpStatusCode.NoContent), (deleted.StatusCode, gone.StatusCode));
    }

    public void Dispose() => _api.Dispose();

    private static Uri Categories(int budget) => new($"/api/budgets/{budget}/categories", UriKind.Relative);

    private async Task<(int Me, int Budget)> OwnBudget()
    {
        var me = await TestUsers.Create(sql);
        return (me, await TestBudgets.Create(sql, me, "Casa"));
    }
}
