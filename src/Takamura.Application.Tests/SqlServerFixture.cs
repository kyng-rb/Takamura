using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Features.Users;
using Takamura.Application.Infrastructure.Database;
using Testcontainers.MsSql;

namespace Takamura.Application.Tests;

/// <summary>
/// A throwaway SQL Server for the whole test run, with this repo's migrations applied (NFR-TEST-02).
/// Never the local development database. Shared by both test projects (linked into Takamura.API.Tests).
/// Tests don't clean up: each one creates its own users, so their data never meets.
/// </summary>
public sealed class SqlServerFixture : IAsyncLifetime
{
    private readonly MsSqlContainer _container = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest")
        .WithEnvironment("MSSQL_MEMORY_LIMIT_MB", "1024")
        .Build();

    public string ConnectionString { get; private set; } = string.Empty;

    public async Task InitializeAsync()
    {
        await _container.StartAsync();
        ConnectionString = new SqlConnectionStringBuilder(_container.GetConnectionString()) { InitialCatalog = "Takamura" }.ConnectionString;
        await using var db = CreateContext(new CurrentUser());
        await db.Database.MigrateAsync();
    }

    public TakamuraDbContext CreateContext(CurrentUser currentUser) =>
        new(new DbContextOptionsBuilder<TakamuraDbContext>().UseSqlServer(ConnectionString).Options, currentUser);

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();
}

[CollectionDefinition(Name)]
public sealed class SqlServerTests : ICollectionFixture<SqlServerFixture>, ICollectionFixture<AzuriteFixture>
{
    public const string Name = "SQL Server";
}
