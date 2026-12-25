using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Azure.Storage.Blobs;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Takamura.Application.Features.Categories;
using Takamura.Application.Tests;

namespace Takamura.API.Tests.Features.BillImages;

// UC-045 over HTTP.
[Collection(SqlServerTests.Name)]
public sealed class BillImagesEndpointsTests(SqlServerFixture sql, AzuriteFixture azurite) : IDisposable
{
    private readonly TakamuraApi _api = new(sql.ConnectionString, settings => settings["ConnectionStrings:TakamuraImages"] = azurite.ConnectionString);

    [Fact]
    public async Task Adds_an_image_shows_it_and_removes_it_with_its_version()
    {
        var (bill, client) = await Arrange();

        var created = await Upload(client, bill, TestImages.Png);
        var body = await created.Content.ReadFromJsonAsync<JsonElement>();
        var shown = await client.GetAsync(created.Headers.Location!);
        var listed = (await client.GetFromJsonAsync<JsonElement>(Uri($"bills/{bill}"))).GetProperty("images");
        var missing = await client.DeleteAsync(created.Headers.Location!);
        var stale = await client.Send(HttpMethod.Delete, created.Headers.Location!, "\"1\"");
        var deleted = await client.Send(HttpMethod.Delete, created.Headers.Location!, created.Headers.ETag!.Tag);

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal($"/api/bill-images/{body.GetProperty("id").GetInt32()}", created.Headers.Location!.ToString());
        Assert.Equal($"\"{body.GetProperty("rowVersion").GetString()}\"", created.Headers.ETag.Tag);
        Assert.Equal(TestImages.Png, await shown.Content.ReadAsByteArrayAsync());
        Assert.Equal(("image/png", "nosniff", true), (shown.Content.Headers.ContentType!.ToString(), shown.Headers.GetValues("X-Content-Type-Options").Single(), shown.Headers.CacheControl!.Private));
        Assert.Equal(body.GetRawText(), Assert.Single(listed.EnumerateArray()).GetRawText());
        await ProblemAssert.Is(missing, (HttpStatusCode)428, "If-Match is required");
        await ProblemAssert.Is(stale, HttpStatusCode.PreconditionFailed, "Image was changed by someone else");
        await ProblemAssert.Gone(deleted, client, created.Headers.Location!);
    }

    [Fact]
    public async Task Says_what_is_wrong_with_an_upload()
    {
        var (bill, client) = await Arrange();

        await ProblemAssert.Is(await Upload(client, bill, "hola"u8.ToArray()), HttpStatusCode.BadRequest, "Image must be a JPEG, PNG or WebP");
        await ProblemAssert.Is(await Upload(client, bill, TestImages.JpegOf((5 * 1024 * 1024) + 1)), HttpStatusCode.RequestEntityTooLarge, "Image must be at most 5 MB");
        await ProblemAssert.Is(await Upload(client, bill, TestImages.Jpeg, field: "other"), HttpStatusCode.BadRequest, "Image is required");
        await ProblemAssert.Is(await Upload(client, int.MaxValue, TestImages.Jpeg), HttpStatusCode.NotFound, "Bill does not exist");
        Assert.Equal(HttpStatusCode.Unauthorized, (await Upload(_api.CreateClient(), bill, TestImages.Jpeg)).StatusCode);
    }

    [Fact]
    public void The_api_does_not_start_without_a_place_for_the_images()
    {
        using var api = new TakamuraApi(sql.ConnectionString, settings => settings["ConnectionStrings:TakamuraImages"] = " ");

        Assert.Equal("ConnectionStrings:TakamuraImages is required", Assert.Throws<InvalidOperationException>(() => api.CreateClient()).Message);
    }

    // DEC-026: started 31 days from now, when the removed image can no longer be needed.
    [Fact]
    public async Task The_daily_cleanup_runs_on_start_when_it_is_on()
    {
        var (bill, client) = await Arrange();
        var kept = await Upload(client, bill, TestImages.Jpeg);
        var removed = await Upload(client, bill, TestImages.Png);
        await client.Send(HttpMethod.Delete, removed.Headers.Location!, removed.Headers.ETag!.Tag);
        var files = new BlobContainerClient(azurite.ConnectionString, "bill-images");
        var before = await files.GetBlobsAsync().CountAsync();

        using var api = new TakamuraApi(sql.ConnectionString, settings => (settings["ConnectionStrings:TakamuraImages"], settings["BillImages:Enabled"]) = (azurite.ConnectionString, "true"));
        using var later = api.WithWebHostBuilder(builder => builder.ConfigureTestServices(services => services.AddSingleton<TimeProvider>(new TestTime(DateTimeOffset.UtcNow.AddDays(31)))));
        using var started = later.CreateClient();

        // It runs on its own: wait for it, at most 30 seconds.
        for (var attempt = 0; attempt < 60 && await files.GetBlobsAsync().CountAsync() == before; attempt++)
        {
            await Task.Delay(500);
        }

        Assert.True(await files.GetBlobsAsync().CountAsync() < before);
        Assert.Equal(TestImages.Jpeg, await client.GetByteArrayAsync(kept.Headers.Location!));
    }

    public void Dispose() => _api.Dispose();

    private static Uri Uri(string path) => new($"/api/{path}", UriKind.Relative);

    // Declared as something else on purpose: only the bytes count.
    private static async Task<HttpResponseMessage> Upload(HttpClient client, int bill, byte[] content, string field = "file")
    {
        using var file = new ByteArrayContent(content);
        file.Headers.ContentType = new MediaTypeHeaderValue("text/html");
        using var form = new MultipartFormDataContent { { file, field, "receipt.html" } };
        return await client.PostAsync(Uri($"bills/{bill}/images"), form);
    }

    private async Task<(int Bill, HttpClient Client)> Arrange()
    {
        var (me, budget) = await TestServices.OwnBudget(sql);
        var (_, subs) = await TestCategories.Create(sql, me, budget, "Casa", 1, ("Comida", SubCategoryType.Regular));
        return (await TestMoney.Bill(sql, me, budget, "2026-12-15", (subs[0], 10m)), await _api.CreateClient(sql, me));
    }
}
