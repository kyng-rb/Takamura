using Microsoft.EntityFrameworkCore;
using Takamura.Application.Features.Invitations;

namespace Takamura.Application.Tests;

/// <summary>Puts invitations straight into states that take days or other people to reach.</summary>
public static class TestInvitations
{
    public static async Task Expire(SqlServerFixture sql, int invitationId)
    {
        await using var db = sql.CreateContext(new());
        await db.BudgetInvitations.IgnoreQueryFilters().Where(i => i.Id == invitationId)
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.ExpiresAt, DateTime.UtcNow.AddYears(-5)));
    }

    public static async Task Set(SqlServerFixture sql, int invitationId, InvitationState state)
    {
        await using var db = sql.CreateContext(new());
        await db.BudgetInvitations.IgnoreQueryFilters().Where(i => i.Id == invitationId)
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.State, state));
    }

    public static async Task<BudgetInvitation> Read(SqlServerFixture sql, int invitationId)
    {
        await using var db = sql.CreateContext(new());
        return await db.BudgetInvitations.IgnoreQueryFilters().AsNoTracking().SingleAsync(i => i.Id == invitationId);
    }
}
