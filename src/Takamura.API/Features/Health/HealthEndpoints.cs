using Takamura.API.Common;
using Takamura.Application.Features.Health;
using Takamura.Application.Features.Health.Retrieve;

namespace Takamura.API.Features.Health;

/// <summary>UC-038: a month's health under its budget (DEC-019). Not the service's own /health (NFR-OPS-01).</summary>
public static class HealthEndpoints
{
    public static IEndpointRouteBuilder MapHealth(this IEndpointRouteBuilder api)
    {
        api.MapGroup("budgets/{budgetId:int}/health").WithTags("Health")
            .MapGet(string.Empty, async (int budgetId, RetrieveHealthService service, CancellationToken cancellationToken, int? year = null, int? month = null) =>
                (await service.Handle(new RetrieveHealthInput(budgetId, year, month), cancellationToken)).ToHttp())
            .WithName("RetrieveMonthHealth")
            .WithSummary("Check whether a month's budget is in order and list what needs attention")
            .Produces<MonthHealth>()
            .ProducesBudgetProblems();
        return api;
    }
}
