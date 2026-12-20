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
        _ => StatusCodes.Status400BadRequest,
    };
}
