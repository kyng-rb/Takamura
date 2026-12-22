using FluentResults;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Common;
using Takamura.Application.Features.Budgets;
using Takamura.Application.Features.Members;
using Takamura.Application.Features.Members.ChangeRole;
using Takamura.Application.Features.Members.List;
using Takamura.Application.Features.Members.Remove;
using Takamura.Application.Features.Members.Transfer;
using static Takamura.Application.Tests.TestServices;

namespace Takamura.Application.Tests.Features.Members;

// UC-005: GET api/budgets/{id}/members, PATCH / DELETE api/members/{memberId}, POST api/budgets/{id}/transfer-ownership.
[Collection(SqlServerTests.Name)]
public sealed class MembersServiceTests(SqlServerFixture sql)
{
    [Fact]
    public async Task Lists_the_owner_first_then_everyone_by_display_name()
    {
        var team = await Team();
        var gone = await TestBudgets.Member(sql, team.Budget, BudgetRole.Viewer);
        await TestBudgets.RemoveMember(sql, team.Budget, gone);

        var members = (await List(team.Beto, team.Budget)).Value;

        Assert.Equal([(team.Zoe, "Zoe", BudgetRole.Owner), (team.Ana, "Ana", BudgetRole.Viewer), (team.Beto, "Beto", BudgetRole.Editor)], members.Select(m => (m.UserId, m.DisplayName, m.Role)));
        Assert.All(members, m => Assert.False(string.IsNullOrEmpty(m.Email)));
        Assert.IsType<NotFoundError>(Assert.Single((await List(gone, team.Budget)).Errors));
    }

    [Fact]
    public async Task The_owner_changes_another_member_s_role_with_the_version_read()
    {
        var team = await Team();
        var beto = await MemberId(team.Budget, team.Beto);

        var changed = (await ChangeRole(team.Zoe, new(beto, "viewer", await Version(beto)))).Value;
        var same = (await ChangeRole(team.Zoe, new(beto, "Viewer", changed.RowVersion))).Value;

        Assert.Equal((BudgetRole.Viewer, "Beto"), (changed.Role, changed.DisplayName));
        Assert.Equal(changed, same);
        Assert.IsType<PreconditionRequiredError>(Assert.Single((await ChangeRole(team.Zoe, new(beto, "Editor", null))).Errors));
        Assert.IsType<PreconditionFailedError>(Assert.Single((await ChangeRole(team.Zoe, new(beto, "Editor", "1"))).Errors));
    }

    [Fact]
    public async Task Refuses_a_role_change_that_is_not_the_owner_s_to_make()
    {
        var team = await Team();
        var zoe = await MemberId(team.Budget, team.Zoe);
        var ana = await MemberId(team.Budget, team.Ana);

        Assert.Equal("Role must be one of: Editor, Viewer", Assert.Single((await ChangeRole(team.Zoe, new(ana, "Owner", await Version(ana)))).Errors).Message);
        Assert.Equal("The owner's role changes only by transferring ownership", Assert.Single((await ChangeRole(team.Zoe, new(zoe, "Editor", await Version(zoe)))).Errors).Message);
        Assert.IsType<ForbiddenError>(Assert.Single((await ChangeRole(team.Beto, new(ana, "Editor", await Version(ana)))).Errors));
        Assert.Equal("Member does not exist", Assert.IsType<NotFoundError>(Assert.Single((await ChangeRole(team.Zoe, new(int.MaxValue, "Editor", "1"))).Errors)).Message);
        await TestBudgets.Archive(sql, team.Budget);
        Assert.Equal("Budget is archived", Assert.Single((await ChangeRole(team.Zoe, new(ana, "Editor", await Version(ana)))).Errors).Message);
    }

    [Fact]
    public async Task The_owner_removes_others_and_anyone_but_the_owner_leaves_even_in_an_archived_budget()
    {
        var team = await Team();
        var (zoe, ana, beto) = (await MemberId(team.Budget, team.Zoe), await MemberId(team.Budget, team.Ana), await MemberId(team.Budget, team.Beto));
        await TestBudgets.Archive(sql, team.Budget);

        Assert.IsType<ForbiddenError>(Assert.Single((await Remove(team.Beto, new(ana, await Version(ana)))).Errors));
        Assert.Equal("The owner cannot leave the budget; transfer ownership first", Assert.Single((await Remove(team.Zoe, new(zoe, await Version(zoe)))).Errors).Message);
        Assert.IsType<PreconditionFailedError>(Assert.Single((await Remove(team.Zoe, new(ana, "1"))).Errors));
        Assert.True((await Remove(team.Zoe, new(ana, await Version(ana)))).IsSuccess);
        Assert.True((await Remove(team.Beto, new(beto, await Version(beto)))).IsSuccess);

        Assert.Equal([team.Zoe], (await List(team.Zoe, team.Budget)).Value.Select(m => m.UserId));
        Assert.IsType<NotFoundError>(Assert.Single((await List(team.Ana, team.Budget)).Errors));
    }

    [Fact]
    public async Task Transferring_swaps_owner_and_editor_and_the_old_owner_can_no_longer_manage()
    {
        var team = await Team();

        var transferred = await Transfer(team.Zoe, new(team.Budget, team.Ana));

        Assert.True(transferred.IsSuccess);
        Assert.Equal([(team.Ana, BudgetRole.Owner), (team.Beto, BudgetRole.Editor), (team.Zoe, BudgetRole.Editor)], (await List(team.Zoe, team.Budget)).Value.Select(m => (m.UserId, m.Role)));
        Assert.Equal(team.Ana, await Owner(team.Budget));
        Assert.IsType<ForbiddenError>(Assert.Single((await Transfer(team.Zoe, new(team.Budget, team.Beto))).Errors));
    }

    [Fact]
    public async Task Refuses_a_transfer_to_someone_who_cannot_take_it()
    {
        var team = await Team();
        var stranger = await TestUsers.Create(sql);
        await TestBudgets.Create(sql, team.Beto, "casa");

        Assert.Equal("User id is required", Assert.Single((await Transfer(team.Zoe, new(team.Budget, null))).Errors).Message);
        Assert.Equal("You already own this budget", Assert.Single((await Transfer(team.Zoe, new(team.Budget, team.Zoe))).Errors).Message);
        Assert.Equal("Member does not exist", Assert.IsType<NotFoundError>(Assert.Single((await Transfer(team.Zoe, new(team.Budget, stranger))).Errors)).Message);
        Assert.Equal("The new owner already has a budget named Casa", Assert.Single((await Transfer(team.Zoe, new(team.Budget, team.Beto))).Errors).Message);
        Assert.IsType<ForbiddenError>(Assert.Single((await Transfer(team.Ana, new(team.Budget, team.Beto))).Errors));
        await TestBudgets.Archive(sql, team.Budget);
        Assert.Equal("Budget is archived", Assert.Single((await Transfer(team.Zoe, new(team.Budget, team.Ana))).Errors).Message);
        Assert.Equal(team.Zoe, await Owner(team.Budget));
    }

    private sealed record Arranged(int Budget, int Zoe, int Ana, int Beto);

    // Zoe owns "Casa"; Ana is a viewer and Beto an editor.
    private async Task<Arranged> Team()
    {
        var zoe = await TestUsers.Create(sql, "Zoe");
        var budget = await TestBudgets.Create(sql, zoe, "Casa");
        var ana = await TestUsers.Create(sql, "Ana");
        var beto = await TestUsers.Create(sql, "Beto");
        await TestBudgets.AddMember(sql, budget, beto, BudgetRole.Editor);
        await TestBudgets.AddMember(sql, budget, ana, BudgetRole.Viewer);
        return new Arranged(budget, zoe, ana, beto);
    }

    private async Task<int> MemberId(int budgetId, int userId)
    {
        await using var db = sql.CreateContext(new());
        return await db.BudgetMembers.Where(m => m.BudgetId == budgetId && m.UserId == userId).Select(m => m.Id).SingleAsync();
    }

    private async Task<int> Owner(int budgetId)
    {
        await using var db = sql.CreateContext(new());
        return await db.Budgets.IgnoreQueryFilters().Where(b => b.Id == budgetId).Select(b => b.OwnerUserId).SingleAsync();
    }

    private Task<string> Version(int memberId) => TestMoney.Version<BudgetMember>(sql, memberId);

    private Task<Result<IReadOnlyList<MemberItem>>> List(int userId, int budgetId) =>
        Run(sql, userId, (db, access, _) => new ListMembersService(db, access).Handle(new ListMembersInput(budgetId), CancellationToken.None));

    private Task<Result<MemberItem>> ChangeRole(int userId, ChangeRoleInput input) =>
        Run(sql, userId, (db, access, _) => new ChangeRoleService(db, access).Handle(input, CancellationToken.None));

    private Task<Result> Remove(int userId, RemoveMemberInput input) =>
        Run(sql, userId, (db, access, _) => new RemoveMemberService(db, access, TestUsers.SignedIn(userId)).Handle(input, CancellationToken.None));

    private Task<Result> Transfer(int userId, TransferOwnershipInput input) =>
        Run(sql, userId, (db, access, _) => new TransferOwnershipService(db, access, TestUsers.SignedIn(userId)).Handle(input, CancellationToken.None));
}
