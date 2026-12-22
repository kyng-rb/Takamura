using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Tests;

namespace Takamura.API.Tests.Features.Members;

// UC-005 over HTTP.
[Collection(SqlServerTests.Name)]
public sealed class MembersEndpointsTests(SqlServerFixture sql) : IDisposable
{
    private readonly TakamuraApi _api = new(sql.ConnectionString);

    [Fact]
    public async Task The_owner_changes_a_role_hands_the_budget_over_and_then_leaves()
    {
        var me = await TestUsers.Create(sql, "Zoe");
        var budget = await TestBudgets.Create(sql, me, "Casa");
        var ana = await TestBudgets.Member(sql, budget, BudgetRole.Viewer);
        var owner = await _api.CreateClient(sql, me);
        var list = new Uri($"/api/budgets/{budget}/members", UriKind.Relative);

        var members = await owner.GetFromJsonAsync<JsonElement>(list);
        var anaRow = members.EnumerateArray().Single(m => m.GetProperty("userId").GetInt32() == ana);
        var memberUri = new Uri($"/api/members/{anaRow.GetProperty("memberId").GetInt32()}", UriKind.Relative);
        var stale = await owner.Send(HttpMethod.Patch, memberUri, "\"1\"", new { role = "Editor" });
        var changed = await owner.Send(HttpMethod.Patch, memberUri, $"\"{anaRow.GetProperty("rowVersion").GetString()}\"", new { role = "Editor" });
        var transferred = await owner.PostAsJsonAsync(new Uri($"/api/budgets/{budget}/transfer-ownership", UriKind.Relative), new { userId = ana });
        var after = await owner.GetFromJsonAsync<JsonElement>(list);
        var mine = after.EnumerateArray().Single(m => m.GetProperty("userId").GetInt32() == me);
        var left = await owner.Send(HttpMethod.Delete, new Uri($"/api/members/{mine.GetProperty("memberId").GetInt32()}", UriKind.Relative), $"\"{mine.GetProperty("rowVersion").GetString()}\"");

        Assert.Equal(["Owner", "Viewer"], members.EnumerateArray().Select(m => m.GetProperty("role").GetString()));
        await ProblemAssert.Is(stale, HttpStatusCode.PreconditionFailed, "Member was changed by someone else");
        Assert.Equal("Editor", (await changed.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("role").GetString());
        Assert.NotNull(changed.Headers.ETag);
        Assert.Equal(HttpStatusCode.NoContent, transferred.StatusCode);
        Assert.Equal([(ana, "Owner"), (me, "Editor")], after.EnumerateArray().Select(m => (m.GetProperty("userId").GetInt32(), m.GetProperty("role").GetString())));
        Assert.Equal(HttpStatusCode.NoContent, left.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync(list)).StatusCode);
    }

    public void Dispose() => _api.Dispose();
}
