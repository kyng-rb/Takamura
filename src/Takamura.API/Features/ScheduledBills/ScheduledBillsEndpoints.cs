using Microsoft.AspNetCore.Mvc;
using Takamura.API.Common;
using Takamura.Application.Features.ScheduledBills;
using Takamura.Application.Features.ScheduledBills.Change;
using Takamura.Application.Features.ScheduledBills.Create;
using Takamura.Application.Features.ScheduledBills.Delete;
using Takamura.Application.Features.ScheduledBills.List;
using Takamura.Application.Features.ScheduledBills.Retrieve;

namespace Takamura.API.Features.ScheduledBills;

/// <summary>UC-030: schedules under their budget, one schedule by its id (DEC-019). The run is the background service's, never a request's.</summary>
public static class ScheduledBillsEndpoints
{
    public static IEndpointRouteBuilder MapScheduledBills(this IEndpointRouteBuilder api)
    {
        var budgetSchedules = api.MapGroup("budgets/{budgetId:int}/scheduled-bills").WithTags("ScheduledBills");
        budgetSchedules.MapPost(string.Empty, async (int budgetId, ScheduledBillBody body, CreateScheduledBillService service, CancellationToken cancellationToken) =>
                (await service.Handle(new CreateScheduledBillInput(budgetId, body), cancellationToken)).ToCreated(schedule => $"/api/scheduled-bills/{schedule.Id}"))
            .WithName("CreateScheduledBill")
            .WithSummary("Schedule a bill to be recorded once, or again every week, two weeks, month, six months or year")
            .Produces<ScheduledBillItem>(StatusCodes.Status201Created)
            .ProducesBudgetProblems();
        budgetSchedules.MapGet(string.Empty, async (int budgetId, ListScheduledBillsService service, CancellationToken cancellationToken) =>
                (await service.Handle(new ListScheduledBillsInput(budgetId), cancellationToken)).ToHttp())
            .WithName("ListScheduledBills")
            .WithSummary("List the budget's scheduled bills, the next due first")
            .Produces<IReadOnlyList<ScheduledBillItem>>()
            .ProducesBudgetProblems();

        var schedules = api.MapGroup("scheduled-bills").WithTags("ScheduledBills");
        schedules.MapGet("{scheduledBillId:int}", async (int scheduledBillId, RetrieveScheduledBillService service, CancellationToken cancellationToken) =>
                (await service.Handle(new RetrieveScheduledBillInput(scheduledBillId), cancellationToken)).ToVersioned())
            .WithName("RetrieveScheduledBill")
            .WithSummary("Get one scheduled bill")
            .Produces<ScheduledBillItem>()
            .ProducesBudgetProblems();
        schedules.MapPatch("{scheduledBillId:int}", async (int scheduledBillId, ScheduledBillBody body, [FromHeader(Name = EndpointConventions.IfMatch)] string? ifMatch, ChangeScheduledBillService service, CancellationToken cancellationToken) =>
                (await service.Handle(new ChangeScheduledBillInput(scheduledBillId, body, ifMatch), cancellationToken)).ToVersioned())
            .WithName("ChangeScheduledBill")
            .WithSummary("Change a scheduled bill; fields left out keep their value, and a paused one resumes")
            .Produces<ScheduledBillItem>()
            .ProducesChangeProblems();
        schedules.MapDelete("{scheduledBillId:int}", async (int scheduledBillId, [FromHeader(Name = EndpointConventions.IfMatch)] string? ifMatch, DeleteScheduledBillService service, CancellationToken cancellationToken) =>
                (await service.Handle(new DeleteScheduledBillInput(scheduledBillId, ifMatch), cancellationToken)).ToHttp())
            .WithName("DeleteScheduledBill")
            .WithSummary("Stop a scheduled bill; the bills it recorded stay")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesChangeProblems();
        return api;
    }
}
