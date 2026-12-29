using Takamura.API.Common;
using Takamura.Application.Features.ScheduledBills.Run;

namespace Takamura.API.Features.ScheduledBills;

/// <summary>
/// UC-030 run, on start and every 12 hours. The API sleeps when nobody uses it (DEC-027): what fell due meanwhile is caught up when it
/// wakes. More often would keep the free database awake and use up its monthly allowance.
/// </summary>
public sealed class ScheduledBillsWorker(ScheduledBillRunner runner, IConfiguration configuration, ILogger<ScheduledBillsWorker> logger)
    : PeriodicWorker("ScheduledBills", TimeSpan.FromHours(12), configuration, logger)
{
    protected override Task<int> Run(CancellationToken cancellationToken) => runner.RunDue(cancellationToken);
}
