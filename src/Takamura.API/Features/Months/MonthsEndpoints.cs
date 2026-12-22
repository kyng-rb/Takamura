using Microsoft.AspNetCore.Mvc;
using Takamura.API.Common;
using Takamura.Application.Features.Months;
using Takamura.Application.Features.Months.Close;
using Takamura.Application.Features.Months.Delete;
using Takamura.Application.Features.Months.Reopen;
using Takamura.Application.Features.Months.Retrieve;
using Takamura.Application.Features.Months.SetBudget;

namespace Takamura.API.Features.Months;

public sealed record SetMonthBudgetRequest(int? Year, int? Month, decimal? Amount);

/// <summary>
/// UC-022, UC-042, UC-043. The month is read and set under its budget; a month budget is deleted, closed and reopened by its id (DEC-019).
/// The actions are one line each, so they share this file.
/// </summary>
public static class MonthsEndpoints
{
    public static IEndpointRouteBuilder MapMonths(this IEndpointRouteBuilder api)
    {
        var budgetMonths = api.MapGroup("budgets/{budgetId:int}/months").WithTags("Months");
        budgetMonths.MapGet(string.Empty, async (int budgetId, RetrieveMonthService service, CancellationToken cancellationToken, int? year = null, int? month = null) =>
                (await service.Handle(new RetrieveMonthInput(budgetId, year, month), cancellationToken)).ToHttp())
            .WithName("RetrieveMonth")
            .WithSummary("Get the pool and the month budget of a month (this month in GMT-6 by default)")
            .Produces<MonthOverview>()
            .ProducesBudgetProblems();
        budgetMonths.MapPut(
                string.Empty,
                async (int budgetId, SetMonthBudgetRequest request, [FromHeader(Name = EndpointConventions.IfMatch)] string? ifMatch, SetMonthBudgetService service, CancellationToken cancellationToken) =>
                {
                    var plan = await service.Handle(new SetMonthBudgetInput(budgetId, request.Year, request.Month, request.Amount, ifMatch), cancellationToken);
                    return plan.IsSuccess && plan.Value.Created
                        ? plan.ToCreated(p => $"/api/budgets/{budgetId}/months?year={p.Year}&month={p.Month}")
                        : plan.ToVersioned();
                })
            .WithName("SetMonthBudget")
            .WithSummary("Create or replace what a month takes from the pool")
            .Produces<MonthPlan>()
            .Produces<MonthPlan>(StatusCodes.Status201Created)
            .ProducesChangeProblems();

        var months = api.MapGroup("months").WithTags("Months");
        months.MapDelete("{monthBudgetId:int}", async (int monthBudgetId, [FromHeader(Name = EndpointConventions.IfMatch)] string? ifMatch, DeleteMonthBudgetService service, CancellationToken cancellationToken) =>
                (await service.Handle(new DeleteMonthBudgetInput(monthBudgetId, ifMatch), cancellationToken)).ToHttp())
            .WithName("DeleteMonthBudget")
            .WithSummary("Delete an open month budget with no allocations")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesChangeProblems();
        months.MapPost("{monthBudgetId:int}/close", async (int monthBudgetId, [FromHeader(Name = EndpointConventions.IfMatch)] string? ifMatch, CloseMonthService service, CancellationToken cancellationToken) =>
                (await service.Handle(new CloseMonthInput(monthBudgetId, ifMatch), cancellationToken)).ToVersioned())
            .WithName("CloseMonth")
            .WithSummary("Close a month whose budget is assigned exactly")
            .Produces<MonthPlan>()
            .ProducesChangeProblems();
        months.MapPost("{monthBudgetId:int}/reopen", async (int monthBudgetId, [FromHeader(Name = EndpointConventions.IfMatch)] string? ifMatch, ReopenMonthService service, CancellationToken cancellationToken) =>
                (await service.Handle(new ReopenMonthInput(monthBudgetId, ifMatch), cancellationToken)).ToVersioned())
            .WithName("ReopenMonth")
            .WithSummary("Reopen a closed month")
            .Produces<MonthPlan>()
            .ProducesChangeProblems();
        return api;
    }
}
