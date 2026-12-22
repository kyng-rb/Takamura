using Microsoft.Extensions.DependencyInjection;
using Takamura.Application.Features.Members.ChangeRole;
using Takamura.Application.Features.Members.List;
using Takamura.Application.Features.Members.Remove;
using Takamura.Application.Features.Members.Transfer;

namespace Takamura.Application.Features.Members;

public static class MembersModule
{
    public static IServiceCollection AddMembers(this IServiceCollection services)
    {
        services.AddScoped<ListMembersService>();
        services.AddScoped<ChangeRoleService>();
        services.AddScoped<RemoveMemberService>();
        services.AddScoped<TransferOwnershipService>();
        return services;
    }
}
