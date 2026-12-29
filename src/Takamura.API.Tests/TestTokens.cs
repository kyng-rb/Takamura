using System.Security.Cryptography;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Takamura.API.Tests;

/// <summary>Bearer tokens signed with a key that only this test run knows, shaped like Entra's (scope in <c>scp</c>).</summary>
public static class TestTokens
{
    public const string Issuer = "takamura-tests";
    public const string Audience = "takamura-api";
    public const string Scope = "access_as_user";

    public static readonly SymmetricSecurityKey SigningKey = new(RandomNumberGenerator.GetBytes(32));

    /// <summary>Signs the way Entra does (RS256), for the tests of the deployed API.</summary>
    public static readonly RsaSecurityKey EntraKey = new(RSA.Create(2048));

    public static string For(
        string? subject,
        string? email = null,
        string? name = null,
        string scopeClaim = "scp",
        string scope = Scope,
        string issuer = Issuer,
        string audience = Audience,
        DateTime? expires = null,
        SecurityKey? key = null,
        string subjectClaim = "sub")
    {
        var claims = new Dictionary<string, object> { [scopeClaim] = scope };
        Add(claims, subjectClaim, subject);
        Add(claims, "email", email);
        Add(claims, "name", name);
        var expiry = expires ?? DateTime.UtcNow.AddHours(1);

        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = audience,
            Claims = claims,
            NotBefore = expiry.AddHours(-2),
            Expires = expiry,
            SigningCredentials = new SigningCredentials(key ?? SigningKey, key is RsaSecurityKey ? SecurityAlgorithms.RsaSha256 : SecurityAlgorithms.HmacSha256),
        });
    }

    private static void Add(Dictionary<string, object> claims, string name, string? value)
    {
        if (value is not null)
        {
            claims[name] = value;
        }
    }
}
