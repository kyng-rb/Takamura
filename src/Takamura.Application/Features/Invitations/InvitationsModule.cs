using Microsoft.Extensions.DependencyInjection;
using Takamura.Application.Features.Invitations.Cancel;
using Takamura.Application.Features.Invitations.Create;
using Takamura.Application.Features.Invitations.List;

namespace Takamura.Application.Features.Invitations;

public static class InvitationsModule
{
    public static IServiceCollection AddInvitations(this IServiceCollection services)
    {
        services.AddScoped<CreateInvitationService>();
        services.AddScoped<ListInvitationsService>();
        services.AddScoped<CancelInvitationService>();
        return services;
    }
}
