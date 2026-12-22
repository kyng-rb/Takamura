using Microsoft.AspNetCore.Mvc;
using Takamura.API.Common;
using Takamura.Application.Features.SinkingFunds;
using Takamura.Application.Features.SinkingFunds.CloseCycle;
using Takamura.Application.Features.SinkingFunds.DeleteTarget;
using Takamura.Application.Features.SinkingFunds.RetrieveProgress;
using Takamura.Application.Features.SinkingFunds.RetrieveTarget;
using Takamura.Application.Features.SinkingFunds.SetTarget;

namespace Takamura.API.Features.SinkingFunds;

public sealed record SetTargetRequest(decimal? TargetAmount, int? DueYear, int? DueMonth, string? Recurrence, int? StartYear, int? StartMonth);

public sealed record CloseCycleRequest(int? PaidYear, int? PaidMonth);

/// <summary>
/// UC-034 to UC-037: the progress of every fund under its budget; the active target of one fund under the fund's subcategory id (DEC-019).
/// The actions are one line each, so they share this file.
/// </summary>
public static class SinkingFundsEndpoints
{
    public static IEndpointRouteBuilder MapSinkingFunds(this IEndpointRouteBuilder api)
    {
        api.MapGet("budgets/{budgetId:int}/sinking-funds", async (int budgetId, RetrieveProgressService service, CancellationToken cancellationToken, int? year = null, int? month = null) =>
                (await service.Handle(new RetrieveProgressInput(budgetId, year, month), cancellationToken)).ToHttp())
            .WithTags("SinkingFunds")
            .WithName("RetrieveSinkingFunds")
            .WithSummary("Get every sinking fund's progress in a month (this month in GMT-6 by default)")
            .Produces<SinkingFundsReport>()
            .ProducesBudgetProblems();

        var funds = api.MapGroup("sinking-funds/{subCategoryId:int}").WithTags("SinkingFunds");
        funds.MapGet(string.Empty, async (int subCategoryId, RetrieveTargetService service, CancellationToken cancellationToken) =>
                (await service.Handle(new RetrieveTargetInput(subCategoryId), cancellationToken)).ToVersioned())
            .WithName("RetrieveSinkingFundTarget")
            .WithSummary("Get the active target of a sinking fund")
            .Produces<FundTarget>()
            .ProducesProblem(StatusCodes.Status404NotFound);
        funds.MapPut(
                string.Empty,
                async (int subCategoryId, SetTargetRequest request, [FromHeader(Name = EndpointConventions.IfMatch)] string? ifMatch, SetTargetService service, CancellationToken cancellationToken) =>
                {
                    var target = await service.Handle(
                        new SetTargetInput(subCategoryId, request.TargetAmount, request.DueYear, request.DueMonth, request.Recurrence, request.StartYear, request.StartMonth, ifMatch),
                        cancellationToken);
                    return target.IsSuccess && target.Value.Created ? target.ToCreated(t => $"/api/sinking-funds/{t.SubCategoryId}") : target.ToVersioned();
                })
            .WithName("SetSinkingFundTarget")
            .WithSummary("Create or replace the active target of a sinking fund")
            .Produces<FundTarget>()
            .Produces<FundTarget>(StatusCodes.Status201Created)
            .ProducesChangeProblems();
        funds.MapDelete(string.Empty, async (int subCategoryId, [FromHeader(Name = EndpointConventions.IfMatch)] string? ifMatch, DeleteTargetService service, CancellationToken cancellationToken) =>
                (await service.Handle(new DeleteTargetInput(subCategoryId, ifMatch), cancellationToken)).ToHttp())
            .WithName("DeleteSinkingFundTarget")
            .WithSummary("Delete the active target of a sinking fund; the money stays in the envelope")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesChangeProblems();
        funds.MapPost(
                "close-cycle",
                async (int subCategoryId, CloseCycleRequest request, [FromHeader(Name = EndpointConventions.IfMatch)] string? ifMatch, CloseCycleService service, CancellationToken cancellationToken) =>
                    (await service.Handle(new CloseCycleInput(subCategoryId, request.PaidYear, request.PaidMonth, ifMatch), cancellationToken)).ToHttp())
            .WithName("CloseSinkingFundCycle")
            .WithSummary("Close the active cycle once its cost is paid; a yearly goal starts its next cycle")
            .Produces<ClosedCycle>()
            .ProducesChangeProblems();
        return api;
    }
}
