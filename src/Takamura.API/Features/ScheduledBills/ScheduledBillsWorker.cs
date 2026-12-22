using Takamura.Application.Features.ScheduledBills.Run;

namespace Takamura.API.Features.ScheduledBills;

/// <summary>
/// UC-030 run: on start and then every hour. While everything runs locally (DEC-014), what fell due while the API was off is
/// caught up on the next start. <c>ScheduledBills:Enabled</c> = false turns it off (the tests do, to run it themselves).
/// </summary>
public sealed partial class ScheduledBillsWorker(ScheduledBillRunner runner, IConfiguration configuration, ILogger<ScheduledBillsWorker> logger) : BackgroundService
{
    public static readonly TimeSpan Every = TimeSpan.FromHours(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!configuration.GetValue("ScheduledBills:Enabled", true))
        {
            return;
        }

        using var timer = new PeriodicTimer(Every);
        do
        {
            await RunOnce(stoppingToken);
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    // One failed run is logged and the next hour tries again: it must not stop the API.
    private async Task RunOnce(CancellationToken stoppingToken)
    {
        try
        {
            var count = await runner.RunDue(stoppingToken);
            Recorded(logger, count);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            Failed(logger, exception);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Scheduled bills: {Count} recorded")]
    private static partial void Recorded(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Error, Message = "Scheduled bills: the run failed")]
    private static partial void Failed(ILogger logger, Exception exception);
}
