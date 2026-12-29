using System.Diagnostics;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Takamura.Application.Features.Users;
using Takamura.Application.Infrastructure;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Tests.Infrastructure;

// The production database pauses when nobody uses it, and refuses connections for up to a minute while it wakes up.
[Collection(SqlServerTests.Name)]
public sealed class WakingDatabaseTests(SqlServerFixture sql)
{
    [Fact]
    public async Task A_connection_waits_for_a_database_that_is_waking_up()
    {
        var name = $"Waking{Guid.NewGuid():N}";
        await Master($"CREATE DATABASE [{name}]; ALTER DATABASE [{name}] SET OFFLINE");
        await using var services = Services(new SqlConnectionStringBuilder(sql.ConnectionString) { InitialCatalog = name });
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TakamuraDbContext>();

        var opening = db.Database.OpenConnectionAsync();
        await Task.Delay(TimeSpan.FromSeconds(13)); // Longer than the one retry, after 10 seconds, that SqlClient does by default.
        await Master($"ALTER DATABASE [{name}] SET ONLINE");
        await opening;

        Assert.True(await db.Database.CanConnectAsync());
    }

    [Fact]
    public async Task A_wrong_password_fails_without_waiting()
    {
        await using var services = Services(new SqlConnectionStringBuilder(sql.ConnectionString) { Password = "Wrong-password-1" });
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TakamuraDbContext>();
        var watch = Stopwatch.StartNew();

        await Assert.ThrowsAsync<SqlException>(() => db.Database.OpenConnectionAsync());

        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(5), $"It took {watch.Elapsed}");
    }

    private static ServiceProvider Services(SqlConnectionStringBuilder connection)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [$"ConnectionStrings:{InfrastructureModule.ConnectionStringName}"] = connection.ConnectionString,
            })
            .Build();
        return new ServiceCollection().AddLogging().AddInfrastructure(configuration).AddUsers().BuildServiceProvider();
    }

    private async Task Master(string command)
    {
        await using var connection = new SqlConnection(new SqlConnectionStringBuilder(sql.ConnectionString) { InitialCatalog = "master" }.ConnectionString);
        await connection.OpenAsync();
        await using var run = new SqlCommand(command, connection);
        await run.ExecuteNonQueryAsync();
    }
}
