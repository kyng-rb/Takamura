using Microsoft.Extensions.DependencyInjection;
using Takamura.Application.Features.Users.Authenticate;
using Takamura.Application.Features.Users.ChangeMe;
using Takamura.Application.Features.Users.RetrieveMe;

namespace Takamura.Application.Features.Users;

public static class UsersModule
{
    /// <summary>
    /// Who is calling (UC-001): one <see cref="CurrentUser"/> per request, read by services through <see cref="ICurrentUser"/>;
    /// the <c>Auth</c> section; and the Users actions.
    /// </summary>
    public static IServiceCollection AddUsers(this IServiceCollection services)
    {
        services.AddScoped<CurrentUser>();
        services.AddScoped<ICurrentUser>(provider => provider.GetRequiredService<CurrentUser>());
        services.AddOptions<UsersOptions>().BindConfiguration(UsersOptions.Section);
        services.AddScoped<AuthenticateUserService>();
        services.AddScoped<RetrieveMeService>();
        services.AddScoped<ChangeMeService>();
        return services;
    }
}
