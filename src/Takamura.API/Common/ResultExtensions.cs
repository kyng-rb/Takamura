using FluentResults;
using Takamura.Application.Common;

namespace Takamura.API.Common;

/// <summary>Maps a service result to HTTP (NFR-API-02, DEC-010). The only place that knows the status codes.</summary>
public static class ResultExtensions
{
    public static IResult ToHttp(this Result result) =>
        result.IsSuccess ? Results.NoContent() : Problem(result.Errors);

    public static IResult ToHttp<T>(this Result<T> result) =>
        result.IsSuccess ? Results.Ok(result.Value) : Problem(result.Errors);

    /// <summary>200 with the value and its version as ETag (C10).</summary>
    public static IResult ToVersioned<T>(this Result<T> result)
        where T : IVersioned =>
        result.IsSuccess ? new WithETag(Results.Ok(result.Value), result.Value.RowVersion) : Problem(result.Errors);

    /// <summary>201 with the value, its ETag and the Location of its GET (NFR-API-03).</summary>
    public static IResult ToCreated<T>(this Result<T> result, Func<T, string> location)
        where T : IVersioned =>
        result.IsSuccess
            ? new WithETag(Results.Created(location(result.Value), result.Value), result.Value.RowVersion)
            : Problem(result.Errors);

    /// <summary>201 with the value and the Location of its list, for a row the caller never edits (no ETag).</summary>
    public static IResult ToCreatedAt<T>(this Result<T> result, string location) =>
        result.IsSuccess ? Results.Created(location, result.Value) : Problem(result.Errors);

    private static IResult Problem(IReadOnlyList<IError> errors)
    {
        var messages = errors.Select(e => e.Message).ToArray();
        return Results.Problem(
            detail: string.Join(". ", messages),
            statusCode: StatusFor(errors[0]),
            extensions: new Dictionary<string, object?> { ["errors"] = messages });
    }

    private static int StatusFor(IError error) => error switch
    {
        NotFoundError => StatusCodes.Status404NotFound,
        ForbiddenError => StatusCodes.Status403Forbidden,
        PreconditionFailedError => StatusCodes.Status412PreconditionFailed,
        PreconditionRequiredError => StatusCodes.Status428PreconditionRequired,
        TooLargeError => StatusCodes.Status413PayloadTooLarge,
        _ => StatusCodes.Status400BadRequest,
    };

    private sealed class WithETag(IResult inner, string rowVersion) : IResult
    {
        public Task ExecuteAsync(HttpContext httpContext)
        {
            httpContext.Response.Headers.ETag = $"\"{rowVersion}\"";
            return inner.ExecuteAsync(httpContext);
        }
    }
}
