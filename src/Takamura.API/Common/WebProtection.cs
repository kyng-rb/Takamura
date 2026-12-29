using System.Threading.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;

namespace Takamura.API.Common;

/// <summary>A limit of requests per user (NFR-SEC-07) and, once deployed, https only (NFR-SEC-08).</summary>
public static class WebProtection
{
    private const int RequestsPerMinute = 300;

    /// <summary>Callers without a valid token share one limit. The counts live in memory: there is a single instance (NFR-REL-03).</summary>
    public static IServiceCollection AddWebProtection(this IServiceCollection services, string subjectClaim)
    {
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(http => RateLimitPartition.GetFixedWindowLimiter(
                http.User.FindFirst(subjectClaim)?.Value ?? string.Empty,
                _ => new FixedWindowRateLimiterOptions { PermitLimit = RequestsPerMinute, Window = TimeSpan.FromMinutes(1) }));
        });

        // App Service ends https and says so in X-Forwarded-Proto. It is the only way in, so any sender is trusted for that header.
        services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedProto;
            options.KnownIPNetworks.Clear();
            options.KnownProxies.Clear();
        });
        return services.AddHttpsRedirection(options => options.HttpsPort = 443);
    }

    public static void UseHttpsOnly(this IApplicationBuilder app)
    {
        app.UseForwardedHeaders();
        app.UseHsts();
        app.UseHttpsRedirection();
    }
}
