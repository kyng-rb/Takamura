using Takamura.API.Features.Users.RetrieveMe;

namespace Takamura.API.Features.Users;

public static class UsersEndpoints
{
    public static IEndpointRouteBuilder MapUsers(this IEndpointRouteBuilder api)
    {
        var me = api.MapGroup("me").WithTags("Users");
        RetrieveMeEndpoint.Map(me);
        return api;
    }
}
