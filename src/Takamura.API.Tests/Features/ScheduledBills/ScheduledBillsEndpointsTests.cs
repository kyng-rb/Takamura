using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Features.Categories;
using Takamura.Application.Tests;

namespace Takamura.API.Tests.Features.ScheduledBills;

// UC-030 over HTTP: define, read, change and stop a schedule; the run is the background service's, never a request's.
[Collection(SqlServerTests.Name)]
public sealed class ScheduledBillsEndpointsTests(SqlServerFixture sql) : IDisposable
{
    private readonly TakamuraApi _api = new(sql.ConnectionString);

    [Fact]
    public async Task Defines_reads_changes_and_deletes_a_schedule_and_its_history_keeps_the_lines()
    {
        var (me, budget) = await TestServices.OwnBudget(sql);
        var (_, subs) = await TestCategories.Create(sql, me, budget, "Servicios", 1, ("Internet", SubCategoryType.Regular));
        var client = await _api.CreateClient(sql, me);
        var body = new { merchant = "Claro", description = "Fibra", lines = new[] { new { subCategoryId = subs[0], amount = 30 } }, frequency = "Monthly", dayOfMonth = 0, startDate = "2030-01-01" };

        var created = await client.PostAsJsonAsync(new Uri($"/api/budgets/{budget}/scheduled-bills", UriKind.Relative), body);
        var bad = await client.PostAsJsonAsync(new Uri($"/api/budgets/{budget}/scheduled-bills", UriKind.Relative), body with { dayOfMonth = 31 });
        var one = await client.GetAsync(created.Headers.Location);
        var changed = await client.Send(HttpMethod.Patch, created.Headers.Location!, one.Headers.ETag!.Tag, new { frequency = "Weekly" });
        var list = await client.GetFromJsonAsync<JsonElement>(new Uri($"/api/budgets/{budget}/scheduled-bills", UriKind.Relative));
        var deleted = await client.Send(HttpMethod.Delete, created.Headers.Location!, changed.Headers.ETag!.Tag);
        var history = await client.GetFromJsonAsync<JsonElement>(new Uri($"/api/budgets/{budget}/history?entity=ScheduledBill", UriKind.Relative));

        var schedule = await created.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal(("2030-01-31", "Active", "USD"), (schedule.GetProperty("nextDate").GetString(), schedule.GetProperty("state").GetString(), schedule.GetProperty("currency").GetString()));
        await ProblemAssert.Is(bad, HttpStatusCode.BadRequest, "Day of month must be between 0 and 28");
        Assert.Equal("2030-01-01", (await changed.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("nextDate").GetString());
        Assert.Equal("Internet", list[0].GetProperty("lines")[0].GetProperty("subCategory").GetString());
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(created.Headers.Location)).StatusCode);
        Assert.Equal(["Deleted", "Updated", "Created"], history.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("action").GetString()));
        Assert.Equal(30m, history.GetProperty("items")[2].GetProperty("changes").GetProperty("lines")[1][0].GetProperty("originalAmount").GetDecimal());
    }

    [Fact]
    public async Task The_background_service_catches_up_on_start_when_it_is_on()
    {
        var (me, budget) = await TestServices.OwnBudget(sql);
        var (_, subs) = await TestCategories.Create(sql, me, budget, "Servicios", 1, ("Luz", SubCategoryType.Regular));
        var client = await _api.CreateClient(sql, me);
        var created = await client.PostAsJsonAsync(
            new Uri($"/api/budgets/{budget}/scheduled-bills", UriKind.Relative),
            new { merchant = "Disnorte", description = "Luz", lines = new[] { new { subCategoryId = subs[0], amount = 25 } }, frequency = "Monthly", dayOfMonth = 1, startDate = "2020-01-01" });
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        await using (var db = sql.CreateContext(TestUsers.SignedIn(me)))
        {
            await db.Database.ExecuteSqlAsync($"UPDATE ScheduledBills SET NextDate = '2026-01-01' WHERE Id = {id}");
        }

        using var running = new TakamuraApi(sql.ConnectionString, settings => settings["ScheduledBills:Enabled"] = "true");
        using var started = running.CreateClient();
        var dates = await Recorded(id);

        Assert.Equal(new DateOnly(2026, 1, 1), dates[0]);
        Assert.Equal(dates.Count, dates.Distinct().Count());
    }

    // The run starts with the host and runs on its own: wait for its bills, at most 30 seconds.
    private async Task<List<DateOnly>> Recorded(int scheduleId)
    {
        for (var attempt = 0; attempt < 60; attempt++)
        {
            await using var db = sql.CreateContext(TestUsers.SignedIn(0));
            var dates = await db.Bills.IgnoreQueryFilters().Where(b => b.ScheduledBillId == scheduleId).OrderBy(b => b.Date).Select(b => b.Date).ToListAsync();
            if (dates.Count > 0 && await db.ScheduledBills.IgnoreQueryFilters().AnyAsync(s => s.Id == scheduleId && s.NextDate > DateOnly.FromDateTime(DateTime.UtcNow.AddHours(-6))))
            {
                return dates;
            }

            await Task.Delay(500);
        }

        throw new TimeoutException("The background service recorded nothing");
    }

    public void Dispose() => _api.Dispose();
}
