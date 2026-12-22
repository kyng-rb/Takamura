using Microsoft.AspNetCore.Mvc;
using Takamura.API.Common;
using Takamura.Application.Features.Allocations.Assign;
using Takamura.Application.Features.Allocations.Copy;
using Takamura.Application.Features.Allocations.Delete;
using Takamura.Application.Features.Allocations.List;
using Takamura.Application.Features.Allocations.Retrieve;

namespace Takamura.API.Features.Allocations;

public sealed record SetAllocationsRequest(int? Year, int? Month, IReadOnlyList<AllocationItem>? Allocations);

public sealed record CopyAllocationsRequest(int? FromYear, int? FromMonth, int? ToYear, int? ToMonth, string? SinkingFunds);

/// <summary>UC-019, UC-024, UC-020, UC-023: a month's allocations under their budget, one allocation by its id (DEC-019).</summary>
public static class AllocationsEndpoints
{
    public static IEndpointRouteBuilder MapAllocations(this IEndpointRouteBuilder api)
    {
        var budgetAllocations = api.MapGroup("budgets/{budgetId:int}/allocations").WithTags("Allocations");
        budgetAllocations.MapPut(string.Empty, async (int budgetId, SetAllocationsRequest request, SetAllocationsService service, CancellationToken cancellationToken) =>
                (await service.Handle(new SetAllocationsInput(budgetId, request.Year, request.Month, request.Allocations), cancellationToken)).ToHttp())
            .WithName("SetAllocations")
            .WithSummary("Set the amount of each listed envelope in one month, all or none")
            .Produces<AssignedMonth>()
            .ProducesChangeProblems();
        budgetAllocations.MapGet(
                string.Empty,
                async (int budgetId, ListAllocationsService service, CancellationToken cancellationToken, int? year = null, int? month = null, int? subCategoryId = null, int? categoryId = null, string? type = null, bool includeEmpty = false) =>
                    (await service.Handle(new ListAllocationsInput(budgetId, year, month, subCategoryId, categoryId, type, includeEmpty), cancellationToken)).ToHttp())
            .WithName("ListAllocations")
            .WithSummary("List allocations of a year or a month in tree order")
            .Produces<AllocationList>()
            .ProducesBudgetProblems();

        api.MapPost("budgets/{budgetId:int}/copy-allocations", async (int budgetId, CopyAllocationsRequest request, CopyAllocationsService service, CancellationToken cancellationToken) =>
                (await service.Handle(new CopyAllocationsInput(budgetId, request.FromYear, request.FromMonth, request.ToYear, request.ToMonth, request.SinkingFunds), cancellationToken)).ToHttp())
            .WithTags("Allocations")
            .WithName("CopyAllocations")
            .WithSummary("Copy a month's allocations into a later month; sinking funds at their suggested amount by default")
            .Produces<CopiedAllocations>()
            .ProducesBudgetProblems();

        var allocations = api.MapGroup("allocations").WithTags("Allocations");
        allocations.MapGet("{allocationId:int}", async (int allocationId, RetrieveAllocationService service, CancellationToken cancellationToken) =>
                (await service.Handle(new RetrieveAllocationInput(allocationId), cancellationToken)).ToVersioned())
            .WithName("RetrieveAllocation")
            .WithSummary("Get one allocation")
            .Produces<AllocationDetail>()
            .ProducesProblem(StatusCodes.Status404NotFound);
        allocations.MapDelete("{allocationId:int}", async (int allocationId, [FromHeader(Name = EndpointConventions.IfMatch)] string? ifMatch, DeleteAllocationService service, CancellationToken cancellationToken) =>
                (await service.Handle(new DeleteAllocationInput(allocationId, ifMatch), cancellationToken)).ToHttp())
            .WithName("DeleteAllocation")
            .WithSummary("Delete an allocation of an open month")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesChangeProblems();
        return api;
    }
}
