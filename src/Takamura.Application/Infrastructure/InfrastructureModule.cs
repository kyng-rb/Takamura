using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Infrastructure;

public static class InfrastructureModule
{
    public const string ConnectionStringName = "TakamuraConnectionString";

    /// <summary>The database and its health check (NFR-OPS-01). Fails at startup when the connection string is missing.</summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(ConnectionStringName);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException($"ConnectionStrings:{ConnectionStringName} is required");
        }

        services.AddDbContext<TakamuraDbContext>(options => options.UseSqlServer(WaitingForWakeUp(connectionString)));
        services.AddHealthChecks().AddDbContextCheck<TakamuraDbContext>();
        services.AddSingleton(TimeProvider.System);
        return services;
    }

    // The free Azure SQL database pauses when idle and refuses connections for about a minute while it wakes up. Only opening
    // is retried: EF's own retries would reject the transactions of BeginBudgetWrite. The last value wins, so the given string can change these.
    private static string WaitingForWakeUp(string connectionString) =>
        $"Connect Retry Count=9;Connect Retry Interval=10;Connect Timeout=100;{connectionString}";
}
