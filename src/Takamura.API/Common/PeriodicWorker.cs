namespace Takamura.API.Common;

/// <summary>
/// Work nobody asks for: on start and then every so often. Setting <paramref name="name"/><c>:Enabled</c> to false turns it off
/// (the tests do, to run it themselves). One failed run is logged and the next one tries again: it must not stop the API.
/// </summary>
public abstract partial class PeriodicWorker(string name, TimeSpan every, IConfiguration configuration, ILogger logger) : BackgroundService
{
    /// <summary>Answers how many things it did.</summary>
    protected abstract Task<int> Run(CancellationToken cancellationToken);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!configuration.GetValue($"{name}:Enabled", true))
        {
            return;
        }

        using var timer = new PeriodicTimer(every);
        do
        {
            await RunOnce(stoppingToken);
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task RunOnce(CancellationToken stoppingToken)
    {
        try
        {
            var count = await Run(stoppingToken);
            Done(logger, name, count);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            Failed(logger, exception, name);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "{Name}: {Count} done")]
    private static partial void Done(ILogger logger, string name, int count);

    [LoggerMessage(Level = LogLevel.Error, Message = "{Name}: the run failed")]
    private static partial void Failed(ILogger logger, Exception exception, string name);
}
