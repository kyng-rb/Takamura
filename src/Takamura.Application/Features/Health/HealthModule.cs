using Microsoft.Extensions.DependencyInjection;
using Takamura.Application.Features.Health.Retrieve;

namespace Takamura.Application.Features.Health;

public static class HealthModule
{
    /// <summary>UC-038: a month's health checks.</summary>
    public static IServiceCollection AddHealth(this IServiceCollection services) => services.AddScoped<RetrieveHealthService>();
}
