using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Takamura.Application.Features.Users;

namespace Takamura.Application.Infrastructure.Database;

/// <summary>Used only by <c>dotnet ef</c>. Reads the connection string from the TakamuraConnectionString environment variable.</summary>
public sealed class TakamuraDbContextFactory : IDesignTimeDbContextFactory<TakamuraDbContext>
{
    public const string EnvironmentVariable = "TakamuraConnectionString";

    public TakamuraDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable(EnvironmentVariable)
            ?? throw new InvalidOperationException($"{EnvironmentVariable} is required");
        var options = new DbContextOptionsBuilder<TakamuraDbContext>().UseSqlServer(connectionString).Options;
        return new TakamuraDbContext(options, new CurrentUser());
    }
}
