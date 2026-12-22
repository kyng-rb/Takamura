using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;

namespace Takamura.API.Common;

/// <summary>
/// JWT bearer tokens from Entra External ID, or from <c>dotnet user-jwts</c> locally (DEC-003, UC-001 step 1).
/// Issuer, audiences and keys come from <c>Authentication:Schemes:Bearer</c> (NFR-OPS-04).
/// </summary>
public static class AuthenticationSetup
{
    public const string Scope = "access_as_user";

    public static IServiceCollection AddTakamuraAuthentication(this IServiceCollection services)
    {
        services.AddAuthentication().AddJwtBearer();

        // Fail closed: a missing issuer or audience in configuration rejects every token instead of accepting any.
        services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
        {
            options.MapInboundClaims = false;
            options.IncludeErrorDetails = false; // A rejected caller isn't told why (expired, wrong key...).
            options.TokenValidationParameters.ValidateIssuer = true;
            options.TokenValidationParameters.ValidateAudience = true;
        });

        // NFR-SEC-01: every endpoint needs a user with the scope, unless it allows anonymous callers (health).
        var policy = new AuthorizationPolicyBuilder()
            .RequireAuthenticatedUser()
            .RequireAssertion(context => Scopes(context.User).Contains(Scope))
            .Build();
        services.AddAuthorizationBuilder().SetDefaultPolicy(policy).SetFallbackPolicy(policy);
        return services;
    }

    // Entra sends one space-separated "scp" claim; dotnet user-jwts sends one "scope" claim per scope.
    private static IEnumerable<string> Scopes(ClaimsPrincipal user) =>
        user.FindAll("scp").Concat(user.FindAll("scope")).SelectMany(claim => claim.Value.Split(' '));
}
