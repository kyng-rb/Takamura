namespace Takamura.API.Common;

public static class EndpointConventions
{
    /// <summary>The header a write on an existing row names its version with (C10).</summary>
    public const string IfMatch = "If-Match";

    /// <summary>What a change to a row addressed by its id can answer besides success: 400, 404, 412 and 428 (C1, C10).</summary>
    public static RouteHandlerBuilder ProducesChangeProblems(this RouteHandlerBuilder endpoint) =>
        endpoint.ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status412PreconditionFailed)
            .ProducesProblem(StatusCodes.Status428PreconditionRequired);

    /// <summary>What a read or a create under a budget can answer besides success: 400 and 404.</summary>
    public static RouteHandlerBuilder ProducesBudgetProblems(this RouteHandlerBuilder endpoint) =>
        endpoint.ProducesProblem(StatusCodes.Status400BadRequest).ProducesProblem(StatusCodes.Status404NotFound);
}
