using Takamura.API.Common;
using Takamura.Application.Features.Invitations.Cancel;
using Takamura.Application.Features.Invitations.Create;
using Takamura.Application.Features.Invitations.List;

namespace Takamura.API.Features.Invitations;

public sealed record CreateInvitationRequest(string? Email, string? Role);

/// <summary>UC-003, UC-004: invitations under their budget, one invitation by its id (DEC-019). The actions are one line each, so they share this file.</summary>
public static class InvitationsEndpoints
{
    public static IEndpointRouteBuilder MapInvitations(this IEndpointRouteBuilder api)
    {
        var budgetInvitations = api.MapGroup("budgets/{budgetId:int}/invitations").WithTags("Invitations");
        budgetInvitations.MapPost(string.Empty, async (int budgetId, CreateInvitationRequest request, CreateInvitationService service, CancellationToken cancellationToken) =>
                (await service.Handle(new CreateInvitationInput(budgetId, request.Email, request.Role), cancellationToken)).ToCreatedAt($"/api/budgets/{budgetId}/invitations"))
            .WithName("CreateInvitation")
            .WithSummary("Invite someone to a budget; the token is returned only here")
            .Produces<CreatedInvitation>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesBudgetProblems();
        budgetInvitations.MapGet(string.Empty, async (int budgetId, ListInvitationsService service, CancellationToken cancellationToken, string? state = null) =>
                (await service.Handle(new ListInvitationsInput(budgetId, state), cancellationToken)).ToHttp())
            .WithName("ListInvitations")
            .WithSummary("List a budget's invitations, newest first")
            .Produces<IReadOnlyList<InvitationItem>>()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesBudgetProblems();

        var invitations = api.MapGroup("invitations").WithTags("Invitations");
        invitations.MapDelete("{invitationId:int}", async (int invitationId, CancelInvitationService service, CancellationToken cancellationToken) =>
                (await service.Handle(new CancelInvitationInput(invitationId), cancellationToken)).ToHttp())
            .WithName("CancelInvitation")
            .WithSummary("Cancel a pending invitation")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesBudgetProblems();
        return api;
    }
}
