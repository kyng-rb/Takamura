using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Takamura.Application.Common;
using Takamura.Application.Features.Users;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Features.ScheduledBills.Run;

/// <summary>
/// UC-030 run, called by the API's background service on start and every hour: every Active schedule due by today (GMT-6, C5)
/// runs in its own scope, signed in as its author, so the bills it records are theirs (C7) and one schedule never stops another.
/// </summary>
public sealed class ScheduledBillRunner(IServiceScopeFactory scopes, TimeProvider time)
{
    /// <summary>Answers how many bills were recorded.</summary>
    public async Task<int> RunDue(CancellationToken cancellationToken)
    {
        var today = Calendar.Today(time);
        var recorded = 0;
        foreach (var (id, author) in await Due(today, cancellationToken))
        {
            using var scope = scopes.CreateScope();
            scope.ServiceProvider.GetRequiredService<CurrentUser>().SignIn(author);
            recorded += await scope.ServiceProvider.GetRequiredService<ScheduledBillRun>().Run(id, today, cancellationToken);
        }

        return recorded;
    }

    // Nobody is signed in here, so the membership filter is lifted; deleted schedules stay hidden.
    private async Task<List<(int Id, int Author)>> Due(DateOnly today, CancellationToken cancellationToken)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TakamuraDbContext>();
        var due = await db.ScheduledBills.IgnoreQueryFilters([TakamuraDbContext.MembershipFilter])
            .Where(s => s.LastError == null && s.NextDate <= today && (s.EndDate == null || s.NextDate <= s.EndDate))
            .OrderBy(s => s.Id)
            .Select(s => new { s.Id, s.AuthorUserId })
            .ToListAsync(cancellationToken);
        return [.. due.Select(s => (s.Id, s.AuthorUserId))];
    }
}
