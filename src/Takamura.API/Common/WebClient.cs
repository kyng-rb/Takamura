namespace Takamura.API.Common;

/// <summary>
/// The web client, served by the API once deployed (DEC-024): one origin, so CORS stays closed (NFR-SEC-08). Its files are public;
/// they hold no data. The deploy puts them in wwwroot; without them these addresses answer 404.
/// </summary>
public static class WebClient
{
    private const string Page = "index.html";

    // The page names the files of its release; an old one kept by the browser would ask for files that are gone.
    private static readonly StaticFileOptions AlwaysFresh = new()
    {
        OnPrepareResponse = file => file.Context.Response.Headers.CacheControl = "no-cache",
    };

    /// <summary>What a browser may do with an answer: load only our files, and talk only to us and to the sign-in.</summary>
    public static void UseBrowserRules(this IApplicationBuilder app, string signIn)
    {
        var policy = string.Join("; ",
            "default-src 'self'",
            $"connect-src 'self' {new Uri(signIn).GetLeftPart(UriPartial.Authority)}",
            "img-src 'self' blob: data:",
            "style-src 'self' 'unsafe-inline'", // Mantine writes style attributes.
            "font-src 'self' data:",
            "object-src 'none'",
            "base-uri 'none'",
            "form-action 'self'",
            "frame-ancestors 'none'");
        app.Use((http, next) =>
        {
            http.Response.Headers.ContentSecurityPolicy = policy;
            http.Response.Headers.XContentTypeOptions = "nosniff";
            http.Response.Headers["Referrer-Policy"] = "no-referrer";
            return next(http);
        });
    }

    /// <summary>Its files, and its page for every address that isn't a file or the API's: the client reads the rest of the address itself.</summary>
    public static void MapWebClient(this WebApplication app)
    {
        app.MapStaticAssets().AllowAnonymous().DisableRateLimiting();
        app.MapFallbackToFile("/", Page, AlwaysFresh).AllowAnonymous().DisableRateLimiting();
        app.MapFallbackToFile("{*path:nonfile:regex(^(?!(api|openapi|scalar)(/|$)))}", Page, AlwaysFresh).AllowAnonymous().DisableRateLimiting();
    }
}
