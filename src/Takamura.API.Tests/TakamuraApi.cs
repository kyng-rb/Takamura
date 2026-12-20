using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Takamura.API.Tests;

/// <summary>The real API in memory, pointed at the given connection string.</summary>
public sealed class TakamuraApi(string? connectionString) : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder
            .UseEnvironment("Testing")
            .UseSetting("ConnectionStrings:TakamuraConnectionString", connectionString ?? string.Empty);
}
