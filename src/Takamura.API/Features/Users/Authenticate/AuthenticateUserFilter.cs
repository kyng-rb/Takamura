using System.Security.Claims;
using Takamura.API.Common;
using Takamura.Application.Features.Users.Authenticate;

namespace Takamura.API.Features.Users.Authenticate;

/// <summary>
/// UC-001 steps 2–3 on every <c>api</c> route: reads the subject from the claim named in <c>Auth:SubjectClaim</c>
/// (<c>oid</c> with Entra, <c>sub</c> with <c>dotnet user-jwts</c>) and signs the user in before the endpoint runs.
/// </summary>
public sealed class AuthenticateUserFilter(string subjectClaim) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var http = context.HttpContext;
        var subject = Claim(http.User, subjectClaim);
        if (string.IsNullOrWhiteSpace(subject))
        {
            return Results.Problem(statusCode: StatusCodes.Status401Unauthorized);
        }

        var mayJoin = http.GetEndpoint()?.Metadata.GetMetadata<TakesInvitation>() is not null;
        var input = new AuthenticateUserInput(subject, Claim(http.User, "email"), Claim(http.User, "name"), mayJoin);
        var result = await http.RequestServices.GetRequiredService<AuthenticateUserService>().Handle(input, http.RequestAborted);
        return result.IsSuccess ? await next(context) : result.ToHttp();
    }

    private static string? Claim(ClaimsPrincipal user, string type) => user.FindFirst(type)?.Value;
}

/// <summary>Marks the routes a person with no account may call, holding an invitation (UC-004); every other route answers them 403.</summary>
public sealed class TakesInvitation
{
    public static readonly TakesInvitation Instance = new();

    private TakesInvitation()
    {
    }
}
