using System.Security.Cryptography;
using System.Text;
using FluentResults;
using Takamura.Application.Common;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Features.Invitations;
using Takamura.Application.Features.Invitations.Cancel;
using Takamura.Application.Features.Invitations.Create;
using Takamura.Application.Features.Invitations.List;
using static Takamura.Application.Tests.TestServices;

namespace Takamura.Application.Tests.Features.Invitations;

// UC-003: POST / GET api/budgets/{id}/invitations, DELETE api/invitations/{invitationId}, by the owner. Today is 2027-03-01T12:00Z.
[Collection(SqlServerTests.Name)]
public sealed class InvitationsServiceTests(SqlServerFixture sql)
{
    [Fact]
    public async Task The_owner_invites_by_email_and_gets_the_token_once_while_only_its_hash_is_kept()
    {
        var (me, budget) = await OwnBudget(sql);

        var invitation = (await Invite(me, new(budget, "  Luis@Example.com ", "editor"))).Value;

        Assert.Equal(new DateTime(2027, 3, 8, 12, 0, 0, DateTimeKind.Utc), invitation.ExpiresAt);
        Assert.Empty(invitation.Warnings);
        Assert.Equal(43, invitation.Token.Length);
        var stored = await TestInvitations.Read(sql, invitation.Id);
        Assert.Equal(SHA256.HashData(Encoding.UTF8.GetBytes(invitation.Token)), stored.TokenHash);
        var listed = Assert.Single((await List(me, new(budget, null))).Value);
        Assert.Equal((invitation.Id, "Luis@Example.com", BudgetRole.Editor, InvitationStatus.Pending), (listed.Id, listed.Email, listed.Role, listed.State));
    }

    [Fact]
    public async Task Returns_every_input_error_together()
    {
        var (me, budget) = await OwnBudget(sql);

        Assert.Equal(["Email is required", "Role must be one of: Editor, Viewer"], Messages(await Invite(me, new(budget, "  ", "Owner"))));
        Assert.Equal(["Email must be a valid email address", "Role must be one of: Editor, Viewer"], Messages(await Invite(me, new(budget, "luis at example", null))));
        Assert.Equal(["Email must be at most 100 characters"], Messages(await Invite(me, new(budget, new string('a', 90) + "@example.com", "Viewer"))));
    }

    [Fact]
    public async Task Refuses_a_member_s_email_and_a_second_pending_invitation_but_not_an_expired_or_cancelled_one()
    {
        var (me, budget) = await OwnBudget(sql);
        var myEmail = (await TestUsers.Read(sql, me)).Email;

        var member = await Invite(me, new(budget, myEmail.ToUpperInvariant(), "Viewer"));
        var first = (await Invite(me, new(budget, "luis@example.com", "Viewer"))).Value;
        var twice = await Invite(me, new(budget, "LUIS@example.com", "Editor"));
        await TestInvitations.Expire(sql, first.Id);
        var second = (await Invite(me, new(budget, "luis@example.com", "Viewer"))).Value;
        await Cancel(me, second.Id);
        var third = await Invite(me, new(budget, "luis@example.com", "Viewer"));

        Assert.Equal("A member with this email already exists", Assert.Single(member.Errors).Message);
        Assert.Equal("An invitation for this email is already pending", Assert.Single(twice.Errors).Message);
        Assert.True(third.IsSuccess);
    }

    [Fact]
    public async Task Only_the_owner_of_a_budget_that_is_not_archived_invites()
    {
        var (me, budget) = await OwnBudget(sql);
        var editor = await TestBudgets.Member(sql, budget, BudgetRole.Editor);
        var stranger = await TestUsers.Create(sql);
        var input = new CreateInvitationInput(budget, "luis@example.com", "Viewer");

        Assert.IsType<ForbiddenError>(Assert.Single((await Invite(editor, input)).Errors));
        Assert.IsType<ForbiddenError>(Assert.Single((await List(editor, new(budget, null))).Errors));
        Assert.IsType<NotFoundError>(Assert.Single((await Invite(stranger, input)).Errors));
        await TestBudgets.Archive(sql, budget);
        Assert.Equal("Budget is archived", Assert.Single((await Invite(me, input)).Errors).Message);
    }

    [Fact]
    public async Task Lists_newest_first_with_the_state_each_one_is_in_and_filters_by_it()
    {
        var (me, budget) = await OwnBudget(sql);
        var expired = (await Invite(me, new(budget, "a@example.com", "Viewer"))).Value.Id;
        var accepted = (await Invite(me, new(budget, "b@example.com", "Viewer"))).Value.Id;
        var cancelled = (await Invite(me, new(budget, "c@example.com", "Viewer"))).Value.Id;
        var pending = (await Invite(me, new(budget, "d@example.com", "Editor"))).Value.Id;
        await TestInvitations.Expire(sql, expired);
        await TestInvitations.Set(sql, accepted, InvitationState.Accepted);
        await Cancel(me, cancelled);

        var all = (await List(me, new(budget, null))).Value;

        Assert.Equal(
            [(pending, InvitationStatus.Pending), (cancelled, InvitationStatus.Cancelled), (accepted, InvitationStatus.Accepted), (expired, InvitationStatus.Expired)],
            all.Select(i => (i.Id, i.State)));
        Assert.Equal([expired], (await List(me, new(budget, "expired"))).Value.Select(i => i.Id));
        Assert.Equal([pending], (await List(me, new(budget, "Pending"))).Value.Select(i => i.Id));
        Assert.Equal("State must be one of: Pending, Expired, Accepted, Declined, Cancelled", Assert.Single((await List(me, new(budget, "Open"))).Errors).Message);
    }

    [Fact]
    public async Task Cancelling_ends_a_pending_invitation_and_cancelling_again_changes_nothing()
    {
        var (me, budget) = await OwnBudget(sql);
        var editor = await TestBudgets.Member(sql, budget, BudgetRole.Editor);
        var invitation = (await Invite(me, new(budget, "luis@example.com", "Viewer"))).Value.Id;
        var answered = (await Invite(me, new(budget, "ana@example.com", "Viewer"))).Value.Id;
        await TestInvitations.Set(sql, answered, InvitationState.Declined);
        var (other, otherBudget) = await OwnBudget(sql);
        var elsewhere = (await Invite(other, new(otherBudget, "luis@example.com", "Viewer"))).Value.Id;

        Assert.IsType<ForbiddenError>(Assert.Single((await Cancel(editor, invitation)).Errors));
        Assert.True((await Cancel(me, invitation)).IsSuccess);
        Assert.True((await Cancel(me, invitation)).IsSuccess);
        Assert.Equal(InvitationState.Cancelled, (await TestInvitations.Read(sql, invitation)).State);
        Assert.Equal("Invitation is not pending", Assert.Single((await Cancel(me, answered)).Errors).Message);
        Assert.Equal("Invitation does not exist", Assert.IsType<NotFoundError>(Assert.Single((await Cancel(me, elsewhere)).Errors)).Message);
    }

    private static List<string> Messages(Result<CreatedInvitation> result) => [.. result.Errors.Select(e => e.Message)];

    private Task<Result<CreatedInvitation>> Invite(int userId, CreateInvitationInput input) =>
        Run(sql, userId, (db, access, _) => new CreateInvitationService(db, access, Today).Handle(input, CancellationToken.None));

    private Task<Result<IReadOnlyList<InvitationItem>>> List(int userId, ListInvitationsInput input) =>
        Run(sql, userId, (db, access, _) => new ListInvitationsService(db, access, Today).Handle(input, CancellationToken.None));

    private Task<Result> Cancel(int userId, int invitationId) =>
        Run(sql, userId, (db, access, _) => new CancelInvitationService(db, access).Handle(new CancelInvitationInput(invitationId), CancellationToken.None));
}
