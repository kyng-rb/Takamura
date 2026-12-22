using Microsoft.Extensions.DependencyInjection;

namespace Takamura.Application.Features.Users;

public static class UsersModule
{
    /// <summary>Who is calling (UC-001): one <see cref="CurrentUser"/> per request, read by services through <see cref="ICurrentUser"/>.</summary>
    public static IServiceCollection AddUsers(this IServiceCollection services)
    {
        services.AddScoped<CurrentUser>();
        services.AddScoped<ICurrentUser>(provider => provider.GetRequiredService<CurrentUser>());
        return services;
    }
}
