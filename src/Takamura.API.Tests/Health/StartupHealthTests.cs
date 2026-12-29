using System.Collections.Concurrent;
using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Takamura.Application.Tests;

namespace Takamura.API.Tests.Health;

// DEC-027: the API sleeps when nobody uses it, so it checks itself every time it wakes up.
[Collection(SqlServerTests.Name)]
public sealed class StartupHealthTests(SqlServerFixture sql)
{
    [Fact]
    public async Task On_start_it_logs_that_it_is_healthy() =>
        Assert.Equal(LogLevel.Information, await LevelOf("Health on start: Healthy", sql.ConnectionString));

    [Fact]
    public async Task On_start_it_logs_that_the_database_does_not_answer_and_keeps_running() =>
        Assert.Equal(LogLevel.Error, await LevelOf("Health on start: Unhealthy", HealthTests.DatabaseDown));

    // The check runs on its own: wait for its line, at most 30 seconds.
    private static async Task<LogLevel> LevelOf(string message, string connectionString)
    {
        using var log = new Lines();
        using var api = new TakamuraApi(connectionString);
        using var logged = api.WithWebHostBuilder(builder => builder.ConfigureLogging(logging => logging.AddProvider(log)));
        var client = logged.CreateClient();

        for (var attempt = 0; attempt < 60 && !log.Written.ContainsKey(message); attempt++)
        {
            await Task.Delay(500);
        }

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(new Uri("/api/me", UriKind.Relative))).StatusCode);
        return Assert.Contains(message, (IDictionary<string, LogLevel>)log.Written);
    }

    private sealed class Lines : ILoggerProvider, ILogger
    {
        public ConcurrentDictionary<string, LogLevel> Written { get; } = new();

        public ILogger CreateLogger(string categoryName) => this;

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Written[formatter(state, exception)] = logLevel;

        public void Dispose()
        {
        }
    }
}
