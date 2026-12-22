using Microsoft.AspNetCore.Mvc;
using Takamura.API.Common;
using Takamura.Application.Features.Allocations.Assign;
using Takamura.Application.Features.Allocations.Delete;
using Takamura.Application.Features.Allocations.List;
using Takamura.Application.Features.Allocations.Retrieve;

namespace Takamura.API.Features.Allocations;

public sealed record SetAllocationsRequest(int? Year, int? Month, IReadOnlyList<AllocationItem>? Allocations);

/// <summary>UC-019, UC-024, UC-020: a month's allocations under their budget, one allocation by its id (DEC-019).</summary>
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
