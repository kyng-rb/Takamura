using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Tests;

namespace Takamura.API.Tests.Features.Invitations;

// UC-003 over HTTP.
[Collection(SqlServerTests.Name)]
public sealed class InvitationsEndpointsTests(SqlServerFixture sql) : IDisposable
{
    private readonly TakamuraApi _api = new(sql.ConnectionString);

    [Fact]
    public async Task The_owner_invites_lists_and_cancels_and_an_editor_cannot()
    {
        var me = await TestUsers.Create(sql);
        var budget = await TestBudgets.Create(sql, me, "Casa");
        var owner = await _api.CreateClient(sql, me);
        var editor = await _api.CreateClient(sql, await TestBudgets.Member(sql, budget, BudgetRole.Editor));
        var list = new Uri($"/api/budgets/{budget}/invitations", UriKind.Relative);

        var created = await owner.PostAsJsonAsync(list, new { email = "luis@example.com", role = "Viewer" });
        var invitation = await created.Content.ReadFromJsonAsync<JsonElement>();
        var forbidden = await editor.PostAsJsonAsync(list, new { email = "ana@example.com", role = "Viewer" });
        var listed = await owner.GetFromJsonAsync<JsonElement>(list);
        var cancelled = await owner.DeleteAsync(new Uri($"/api/invitations/{invitation.GetProperty("id").GetInt32()}", UriKind.Relative));
        var filtered = await owner.GetFromJsonAsync<JsonElement>(new Uri($"/api/budgets/{budget}/invitations?state=Cancelled", UriKind.Relative));

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal(list, created.Headers.Location);
        Assert.Equal(43, invitation.GetProperty("token").GetString()!.Length);
        await ProblemAssert.Is(forbidden, HttpStatusCode.Forbidden, "Only the owner can do this");
        var item = Assert.Single(listed.EnumerateArray());
        Assert.Equal(("luis@example.com", "Viewer", "Pending", false), (item.GetProperty("email").GetString(), item.GetProperty("role").GetString(), item.GetProperty("state").GetString(), item.TryGetProperty("token", out _)));
        Assert.Equal(HttpStatusCode.NoContent, cancelled.StatusCode);
        Assert.Single(filtered.EnumerateArray());
    }

    [Fact]
    public async Task A_newcomer_can_only_answer_an_invitation_and_accepting_gives_them_an_account()
    {
        var me = await TestUsers.Create(sql);
        var budget = await TestBudgets.Create(sql, me, "Casa");
        var owner = await _api.CreateClient(sql, me);
        var list = new Uri($"/api/budgets/{budget}/invitations", UriKind.Relative);
        var token = await Token(await owner.PostAsJsonAsync(list, new { email = "luis@example.com", role = "Editor" }));
        var declined = await Token(await owner.PostAsJsonAsync(list, new { email = "rosa@example.com", role = "Viewer" }));
        var luis = _api.CreateClient(TestTokens.For(TestUsers.NewSubject(), "luis.trabajo@example.com", "Luis"));
        var rosa = _api.CreateClient(TestTokens.For(TestUsers.NewSubject(), TestUsers.NewEmail(), "Rosa"));
        var profile = new Uri("/api/me", UriKind.Relative);

        var before = await luis.GetAsync(profile);
        var blank = await luis.PostAsJsonAsync(new Uri("/api/invitations/accept", UriKind.Relative), new { token = " " });
        var accepted = await luis.PostAsJsonAsync(new Uri("/api/invitations/accept", UriKind.Relative), new { token });
        var refused = await rosa.PostAsJsonAsync(new Uri("/api/invitations/decline", UriKind.Relative), new { token = declined });

        await ProblemAssert.Is(before, HttpStatusCode.Forbidden, "You need an invitation to use Takamura");
        await ProblemAssert.Is(blank, HttpStatusCode.BadRequest, "Token is required");
        var joined = await accepted.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal((budget, "Casa", "Editor"), (joined.GetProperty("budgetId").GetInt32(), joined.GetProperty("title").GetString(), joined.GetProperty("role").GetString()));
        Assert.Equal("luis.trabajo@example.com", (await luis.GetFromJsonAsync<JsonElement>(profile)).GetProperty("email").GetString());
        Assert.Equal(HttpStatusCode.OK, (await luis.GetAsync(new Uri($"/api/budgets/{budget}", UriKind.Relative))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, refused.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await rosa.GetAsync(profile)).StatusCode);
    }

    public void Dispose() => _api.Dispose();

    private static async Task<string> Token(HttpResponseMessage created) =>
        (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString()!;
}
