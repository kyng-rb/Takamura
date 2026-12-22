using Takamura.Application.Common;
using Takamura.Application.Features.Budgets;

namespace Takamura.Application.Tests.Features.Budgets;

// C1 and catalog §2: who may read, change and manage a budget. C12: an archived budget is read-only.
[Collection(SqlServerTests.Name)]
public sealed class BudgetAccessTests(SqlServerFixture sql)
{
    [Theory]
    [InlineData(BudgetRole.Owner)]
    [InlineData(BudgetRole.Editor)]
    [InlineData(BudgetRole.Viewer)]
    public async Task Every_member_can_read(BudgetRole role)
    {
        var (budget, me) = await Membership(role);

        Assert.True((await Access(me).CanRead(budget, CancellationToken.None)).IsSuccess);
    }

    [Fact]
    public async Task Someone_who_is_not_a_member_cannot_even_see_the_budget()
    {
        var budget = await TestBudgets.Create(sql, await TestUsers.Create(sql), "Ajeno");
        var access = Access(await TestUsers.Create(sql));

        foreach (var result in new[]
        {
            await access.CanRead(budget, CancellationToken.None),
            await access.CanWrite(budget, CancellationToken.None),
            await access.CanManage(budget, CancellationToken.None),
        })
        {
            Assert.Equal("Budget does not exist", Assert.IsType<NotFoundError>(Assert.Single(result.Errors)).Message);
        }
    }

    [Theory]
    [InlineData(BudgetRole.Owner, true)]
    [InlineData(BudgetRole.Editor, true)]
    [InlineData(BudgetRole.Viewer, false)]
    public async Task Owners_and_editors_can_change_the_budget(BudgetRole role, bool allowed)
    {
        var (budget, me) = await Membership(role);

        var result = await Access(me).CanWrite(budget, CancellationToken.None);

        Assert.Equal(allowed, result.IsSuccess);
        if (!allowed)
        {
            Assert.Equal("Only editors and owners can change this budget", Assert.IsType<ForbiddenError>(Assert.Single(result.Errors)).Message);
        }
    }

    [Theory]
    [InlineData(BudgetRole.Owner, true)]
    [InlineData(BudgetRole.Editor, false)]
    [InlineData(BudgetRole.Viewer, false)]
    public async Task Only_the_owner_can_manage_the_budget(BudgetRole role, bool allowed)
    {
        var (budget, me) = await Membership(role);

        var result = await Access(me).CanManage(budget, CancellationToken.None);

        Assert.Equal(allowed, result.IsSuccess);
        if (!allowed)
        {
            Assert.Equal("Only the owner can do this", Assert.IsType<ForbiddenError>(Assert.Single(result.Errors)).Message);
        }
    }

    [Fact]
    public async Task An_archived_budget_can_be_read_but_not_changed()
    {
        var (budget, me) = await Membership(BudgetRole.Owner);
        await TestBudgets.Archive(sql, budget);
        var access = Access(me);

        Assert.True((await access.CanRead(budget, CancellationToken.None)).IsSuccess);
        Assert.Equal("Budget is archived", Assert.Single((await access.CanWrite(budget, CancellationToken.None)).Errors).Message);
    }

    private async Task<(int Budget, int Me)> Membership(BudgetRole role)
    {
        var owner = await TestUsers.Create(sql);
        var budget = await TestBudgets.Create(sql, owner, "Casa");
        if (role == BudgetRole.Owner)
        {
            return (budget, owner);
        }

        var me = await TestUsers.Create(sql);
        await TestBudgets.AddMember(sql, budget, me, role);
        return (budget, me);
    }

    private BudgetAccess Access(int userId) => new(sql.CreateContext(TestUsers.SignedIn(userId)), TestUsers.SignedIn(userId));
}
