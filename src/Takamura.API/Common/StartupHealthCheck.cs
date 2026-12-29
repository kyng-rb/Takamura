using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Takamura.API.Common;

/// <summary>
/// The API sleeps when nobody uses it (DEC-027), so every start is a wake-up: it checks itself once and logs the result.
/// It never stops the API: GET /health answers the current state.
/// </summary>
public sealed partial class StartupHealthCheck(HealthCheckService health, ILogger<StartupHealthCheck> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var report = await health.CheckHealthAsync(stoppingToken);
        Checked(logger, report.Status == HealthStatus.Healthy ? LogLevel.Information : LogLevel.Error, report.Status);
    }

    [LoggerMessage(Message = "Health on start: {Status}")]
    private static partial void Checked(ILogger logger, LogLevel level, HealthStatus status);
}
