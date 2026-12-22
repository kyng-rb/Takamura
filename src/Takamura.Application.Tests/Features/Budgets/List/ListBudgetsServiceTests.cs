using Takamura.Application.Features.Budgets;
using Takamura.Application.Features.Budgets.List;

namespace Takamura.Application.Tests.Features.Budgets.List;

// UC-014 and C1: a caller lists only the budgets they are a member of, with their role, ordered by title ignoring case.
[Collection(SqlServerTests.Name)]
public sealed class ListBudgetsServiceTests(SqlServerFixture sql)
{
    [Fact]
    public async Task Lists_the_budgets_I_am_a_member_of_with_my_role_and_the_owners_name()
    {
        var me = await TestUsers.Create(sql, displayName: "Ana");
        var partner = await TestUsers.Create(sql, displayName: "Luis");
        var stranger = await TestUsers.Create(sql, displayName: "Eva");
        var casa = await TestBudgets.Create(sql, me, "casa");
        var auto = await TestBudgets.Create(sql, me, "Auto");
        var shared = await TestBudgets.Create(sql, partner, "Boda");
        await TestBudgets.AddMember(sql, shared, me, BudgetRole.Editor);
        await TestBudgets.Create(sql, partner, "Solo de Luis");
        await TestBudgets.Create(sql, stranger, "Ajeno");

        var budgets = await List(me);

        Assert.Equal(
            [(auto, "Auto", BudgetRole.Owner, "Ana"), (shared, "Boda", BudgetRole.Editor, "Luis"), (casa, "casa", BudgetRole.Owner, "Ana")],
            budgets.Select(b => (b.Id, b.Title, b.Role, b.OwnerDisplayName)));
        Assert.All(budgets, b => Assert.False(string.IsNullOrEmpty(b.RowVersion)));
    }

    [Fact]
    public async Task Archived_budgets_are_hidden_unless_asked_for()
    {
        var me = await TestUsers.Create(sql);
        var open = await TestBudgets.Create(sql, me, "2028");
        var archived = await TestBudgets.Create(sql, me, "2027");
        await TestBudgets.Archive(sql, archived);

        Assert.Equal([open], (await List(me)).Select(b => b.Id));
        Assert.Equal([(archived, true), (open, false)], (await List(me, includeArchived: true)).Select(b => (b.Id, b.Archived)));
    }

    [Fact]
    public async Task A_removed_member_no_longer_sees_the_budget()
    {
        var me = await TestUsers.Create(sql);
        var shared = await TestBudgets.Create(sql, await TestUsers.Create(sql), "Boda");
        await TestBudgets.AddMember(sql, shared, me, BudgetRole.Viewer);
        await TestBudgets.RemoveMember(sql, shared, me);

        Assert.Empty(await List(me));
    }

    private async Task<IReadOnlyList<BudgetSummary>> List(int userId, bool includeArchived = false)
    {
        var currentUser = TestUsers.SignedIn(userId);
        await using var db = sql.CreateContext(currentUser);
        return (await new ListBudgetsService(db, currentUser).Handle(new ListBudgetsInput(includeArchived), CancellationToken.None)).Value;
    }
}
