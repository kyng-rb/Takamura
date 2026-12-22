using Microsoft.AspNetCore.Mvc;
using Takamura.API.Common;
using Takamura.Application.Features.Members;
using Takamura.Application.Features.Members.ChangeRole;
using Takamura.Application.Features.Members.List;
using Takamura.Application.Features.Members.Remove;
using Takamura.Application.Features.Members.Transfer;

namespace Takamura.API.Features.Members;

public sealed record ChangeRoleRequest(string? Role);

public sealed record TransferOwnershipRequest(int? UserId);

/// <summary>UC-005: a budget's members under the budget, one member by its id (DEC-019). The actions are one line each, so they share this file.</summary>
public static class MembersEndpoints
{
    public static IEndpointRouteBuilder MapMembers(this IEndpointRouteBuilder api)
    {
        var budget = api.MapGroup("budgets/{budgetId:int}").WithTags("Members");
        budget.MapGet("members", async (int budgetId, ListMembersService service, CancellationToken cancellationToken) =>
                (await service.Handle(new ListMembersInput(budgetId), cancellationToken)).ToHttp())
            .WithName("ListMembers")
            .WithSummary("List who has access to a budget, the owner first")
            .Produces<IReadOnlyList<MemberItem>>()
            .ProducesBudgetProblems();
        budget.MapPost("transfer-ownership", async (int budgetId, TransferOwnershipRequest request, TransferOwnershipService service, CancellationToken cancellationToken) =>
                (await service.Handle(new TransferOwnershipInput(budgetId, request.UserId), cancellationToken)).ToHttp())
            .WithName("TransferOwnership")
            .WithSummary("Make another member the owner; the current owner becomes an editor")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesBudgetProblems();

        var members = api.MapGroup("members/{memberId:int}").WithTags("Members");
        members.MapPatch(string.Empty, async (int memberId, ChangeRoleRequest request, [FromHeader(Name = EndpointConventions.IfMatch)] string? ifMatch, ChangeRoleService service, CancellationToken cancellationToken) =>
                (await service.Handle(new ChangeRoleInput(memberId, request.Role, ifMatch), cancellationToken)).ToVersioned())
            .WithName("ChangeMemberRole")
            .WithSummary("Change another member's role between Editor and Viewer")
            .Produces<MemberItem>()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesChangeProblems();
        members.MapDelete(string.Empty, async (int memberId, [FromHeader(Name = EndpointConventions.IfMatch)] string? ifMatch, RemoveMemberService service, CancellationToken cancellationToken) =>
                (await service.Handle(new RemoveMemberInput(memberId, ifMatch), cancellationToken)).ToHttp())
            .WithName("RemoveMember")
            .WithSummary("Remove a member, or leave the budget yourself")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesChangeProblems();
        return api;
    }
}
