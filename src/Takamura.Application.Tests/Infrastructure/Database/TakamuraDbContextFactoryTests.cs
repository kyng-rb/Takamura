using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Takamura.Application.Infrastructure.Database;

namespace Takamura.Application.Tests.Infrastructure.Database;

// dotnet ef reads the database from the TakamuraConnectionString environment variable (CLAUDE.md, Commands).
// The only tests that touch this variable, so they don't run in parallel with anything that reads it.
public sealed class TakamuraDbContextFactoryTests : IDisposable
{
    private readonly string? _original = Environment.GetEnvironmentVariable(TakamuraDbContextFactory.EnvironmentVariable);

    [Fact]
    public void Uses_the_connection_string_from_the_environment()
    {
        Environment.SetEnvironmentVariable(
            TakamuraDbContextFactory.EnvironmentVariable, "Server=localhost,1433;Database=Anything;TrustServerCertificate=True");

        using var context = new TakamuraDbContextFactory().CreateDbContext([]);

        var target = new SqlConnectionStringBuilder(context.Database.GetConnectionString());
        Assert.Equal(("localhost,1433", "Anything"), (target.DataSource, target.InitialCatalog));
    }

    [Fact]
    public void Fails_with_a_clear_message_when_the_variable_is_missing()
    {
        Environment.SetEnvironmentVariable(TakamuraDbContextFactory.EnvironmentVariable, null);

        var error = Assert.Throws<InvalidOperationException>(() => new TakamuraDbContextFactory().CreateDbContext([]));

        Assert.Equal("TakamuraConnectionString is required", error.Message);
    }

    public void Dispose() => Environment.SetEnvironmentVariable(TakamuraDbContextFactory.EnvironmentVariable, _original);
}
