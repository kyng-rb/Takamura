using FluentResults;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Features.Invitations;
using Takamura.Application.Features.Invitations.Accept;
using Takamura.Application.Features.Invitations.Create;
using Takamura.Application.Features.Invitations.Decline;
using Takamura.Application.Features.Users;
using static Takamura.Application.Tests.TestServices;

namespace Takamura.Application.Tests.Features.Invitations;

// UC-004: POST api/invitations/accept | decline { token }. Having the token is the proof; the account's email may differ.
[Collection(SqlServerTests.Name)]
public sealed class AnswerInvitationServiceTests(SqlServerFixture sql)
{
    [Fact]
    public async Task A_user_joins_with_the_role_offered_and_accepting_again_answers_the_same()
    {
        var (owner, budget, token, id) = await Invited("Viewer");
        var luis = await TestUsers.Create(sql, "Luis");

        var joined = (await Accept(Signed(luis), token)).Value;
        var again = (await Accept(Signed(luis), token)).Value;

        Assert.Equal(new JoinedBudget(budget, "Casa", BudgetRole.Viewer), joined);
        Assert.Equal(joined, again);
        Assert.Equal(InvitationState.Accepted, (await TestInvitations.Read(sql, id)).State);
        Assert.Equal([(owner, BudgetRole.Owner), (luis, BudgetRole.Viewer)], await Members(budget));
    }

    [Fact]
    public async Task A_newcomer_gets_an_account_by_accepting_and_none_by_declining()
    {
        var (_, budget, token, _) = await Invited("Editor");
        var (_, _, declined, _) = await Invited("Viewer");
        var newcomer = new Newcomer(TestUsers.NewSubject(), TestUsers.NewEmail(), "Luis");
        var refuser = new Newcomer(TestUsers.NewSubject(), TestUsers.NewEmail(), "Rosa");
        var arriving = Arriving(newcomer);

        var joined = await Accept(arriving, token);
        var refused = await Decline(Arriving(refuser), declined);

        Assert.Equal(BudgetRole.Editor, joined.Value.Role);
        var user = await User(newcomer.Subject);
        Assert.Equal((newcomer.Email, "Luis", (int?)user.Id), (user.Email, user.DisplayName, arriving.SignedInId));
        Assert.Contains((user.Id, BudgetRole.Editor), await Members(budget));
        Assert.True(refused.IsSuccess);
        Assert.False(await HasUser(refuser.Subject));
    }

    [Fact]
    public async Task Every_token_that_cannot_be_used_is_one_that_does_not_exist()
    {
        var luis = await TestUsers.Create(sql);
        var (_, _, expired, expiredId) = await Invited("Viewer");
        var (_, _, cancelled, cancelledId) = await Invited("Viewer");
        var (_, archivedBudget, archived, _) = await Invited("Viewer");
        var (_, deletedBudget, deleted, _) = await Invited("Viewer");
        var (_, _, taken, _) = await Invited("Viewer");
        await TestInvitations.Expire(sql, expiredId);
        await TestInvitations.Set(sql, cancelledId, InvitationState.Cancelled);
        await TestBudgets.Archive(sql, archivedBudget);
        await TestBudgets.Delete(sql, deletedBudget);
        await Accept(Signed(await TestUsers.Create(sql)), taken);

        Assert.Equal("Token is required", Assert.Single((await Accept(Signed(luis), "  ")).Errors).Message);
        Assert.Equal("Token is required", Assert.Single((await Decline(Signed(luis), null)).Errors).Message);
        foreach (var token in new[] { "not-a-token", expired, cancelled, archived, deleted, taken })
        {
            Assert.Equal("Invitation does not exist", Assert.IsType<NotFoundError>(Assert.Single((await Accept(Signed(luis), token)).Errors)).Message);
            Assert.IsType<NotFoundError>(Assert.Single((await Decline(Signed(luis), token)).Errors));
        }
    }

    [Fact]
    public async Task A_member_cannot_join_again_and_a_declined_invitation_is_gone()
    {
        var (owner, budget, token, id) = await Invited("Viewer");
        var editor = await TestBudgets.Member(sql, budget, BudgetRole.Editor);

        var member = await Accept(Signed(editor), token);
        var declined = await Decline(Signed(editor), token);

        Assert.Equal("You are already a member of this budget", Assert.Single(member.Errors).Message);
        Assert.True(declined.IsSuccess);
        Assert.Equal(InvitationState.Declined, (await TestInvitations.Read(sql, id)).State);
        Assert.IsType<NotFoundError>(Assert.Single((await Accept(Signed(await TestUsers.Create(sql)), token)).Errors));
        Assert.Equal([(owner, BudgetRole.Owner), (editor, BudgetRole.Editor)], await Members(budget));
    }

    [Fact]
    public async Task Two_accepts_at_once_make_one_member_and_both_answer_the_same()
    {
        var (_, budget, token, _) = await Invited("Viewer");
        var luis = await TestUsers.Create(sql);

        var answers = await Task.WhenAll(Accept(Signed(luis), token), Accept(Signed(luis), token));

        Assert.All(answers, a => Assert.Equal(new JoinedBudget(budget, "Casa", BudgetRole.Viewer), a.Value));
        Assert.Single(await Members(budget), m => m.UserId == luis);
    }

    private static CurrentUser Signed(int userId) => TestUsers.SignedIn(userId);

    private static CurrentUser Arriving(Newcomer newcomer)
    {
        var currentUser = new CurrentUser();
        currentUser.Introduce(newcomer);
        return currentUser;
    }

    private async Task<(int Owner, int Budget, string Token, int Id)> Invited(string role)
    {
        var (owner, budget) = await OwnBudget(sql);
        var invitation = (await Run(sql, owner, (db, access, _) =>
            new CreateInvitationService(db, access, TimeProvider.System).Handle(new CreateInvitationInput(budget, TestUsers.NewEmail(), role), CancellationToken.None))).Value;
        return (owner, budget, invitation.Token, invitation.Id);
    }

    private async Task<Result<JoinedBudget>> Accept(CurrentUser currentUser, string? token)
    {
        await using var db = sql.CreateContext(currentUser);
        return await new AcceptInvitationService(db, currentUser, TimeProvider.System).Handle(new AcceptInvitationInput(token), CancellationToken.None);
    }

    private async Task<Result> Decline(CurrentUser currentUser, string? token)
    {
        await using var db = sql.CreateContext(currentUser);
        return await new DeclineInvitationService(db, TimeProvider.System).Handle(new DeclineInvitationInput(token), CancellationToken.None);
    }

    private async Task<List<(int UserId, BudgetRole Role)>> Members(int budgetId)
    {
        await using var db = sql.CreateContext(new());
        var members = await db.BudgetMembers.Where(m => m.BudgetId == budgetId).OrderBy(m => m.Id).Select(m => new { m.UserId, m.Role }).ToListAsync();
        return [.. members.Select(m => (m.UserId, m.Role))];
    }

    private async Task<User> User(string subject)
    {
        await using var db = sql.CreateContext(new());
        return await db.Users.SingleAsync(u => u.ExternalSubject == subject);
    }

    private async Task<bool> HasUser(string subject)
    {
        await using var db = sql.CreateContext(new());
        return await db.Users.AnyAsync(u => u.ExternalSubject == subject);
    }
}
