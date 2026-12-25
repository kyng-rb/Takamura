using Takamura.API.Common;
using Takamura.Application.Features.ScheduledBills.Run;

namespace Takamura.API.Features.ScheduledBills;

/// <summary>
/// UC-030 run, every hour. While everything runs locally (DEC-014), what fell due while the API was off is caught up on the next start.
/// </summary>
public sealed class ScheduledBillsWorker(ScheduledBillRunner runner, IConfiguration configuration, ILogger<ScheduledBillsWorker> logger)
    : PeriodicWorker("ScheduledBills", TimeSpan.FromHours(1), configuration, logger)
{
    protected override Task<int> Run(CancellationToken cancellationToken) => runner.RunDue(cancellationToken);
}
