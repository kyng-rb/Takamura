using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Tokens;

namespace Takamura.API.Common;

/// <summary>
/// JWT bearer tokens from Entra External ID, or from <c>dotnet user-jwts</c> locally (DEC-003, UC-001 step 1).
/// Issuer, audiences and keys come from <c>Authentication:Schemes:Bearer</c> (NFR-OPS-04). Once deployed only Entra's tokens
/// count: the API doesn't start with settings that would trust another tenant or a local key.
/// </summary>
public static class AuthenticationSetup
{
    public const string Scope = "access_as_user";

    public const string Authority = Bearer + ":Authority";

    private const string Bearer = "Authentication:Schemes:Bearer";

    /// <summary>The claim that names the caller: <c>oid</c> with Entra, <c>sub</c> with local tokens. Never one a person can change.</summary>
    public static string SubjectClaim(IConfiguration configuration) =>
        (configuration["Auth:SubjectClaim"] ?? "oid") is var claim and ("oid" or "sub")
            ? claim
            : throw new InvalidOperationException("Auth:SubjectClaim must be oid or sub");

    public static IServiceCollection AddTakamuraAuthentication(this IServiceCollection services, IConfiguration configuration, bool deployed)
    {
        if (deployed)
        {
            RequireEntraOnly(configuration.GetSection(Bearer));
        }

        services.AddAuthentication().AddJwtBearer();

        // Fail closed: a missing issuer or audience in configuration rejects every token instead of accepting any.
        services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
        {
            options.MapInboundClaims = false;
            options.IncludeErrorDetails = false; // A rejected caller isn't told why (expired, wrong key...).
            options.TokenValidationParameters.ValidateIssuer = true;
            options.TokenValidationParameters.ValidateAudience = true;
            if (deployed)
            {
                options.TokenValidationParameters.ValidAlgorithms = [SecurityAlgorithms.RsaSha256];
            }
        });

        // NFR-SEC-01: every endpoint needs a user with the scope, unless it allows anonymous callers (health).
        var policy = new AuthorizationPolicyBuilder()
            .RequireAuthenticatedUser()
            .RequireAssertion(context => Scopes(context.User, deployed).Contains(Scope))
            .Build();
        services.AddAuthorizationBuilder().SetDefaultPolicy(policy).SetFallbackPolicy(policy);
        return services;
    }

    // Entra's signing keys are shared by every tenant: only the issuer of one tenant keeps the others out.
    private static void RequireEntraOnly(IConfigurationSection bearer)
    {
        if (!IsOneTenant(bearer["Authority"]))
        {
            throw new InvalidOperationException($"{Authority} must be the https address of one tenant");
        }

        if (bearer.GetSection("SigningKeys").Exists())
        {
            throw new InvalidOperationException($"{Bearer}:SigningKeys is only for local tokens");
        }
    }

    // A tenant is named by its id; "common" and "organizations" stand for many.
    private static bool IsOneTenant(string? authority) =>
        Uri.TryCreate(authority, UriKind.Absolute, out var address)
        && address.Scheme == Uri.UriSchemeHttps
        && address.Segments.Any(segment => Guid.TryParse(segment.TrimEnd('/'), out _));

    // Entra sends one space-separated "scp" claim; dotnet user-jwts sends one "scope" claim per scope.
    private static IEnumerable<string> Scopes(ClaimsPrincipal user, bool deployed) =>
        user.FindAll("scp").Concat(deployed ? [] : user.FindAll("scope")).SelectMany(claim => claim.Value.Split(' '));
}
