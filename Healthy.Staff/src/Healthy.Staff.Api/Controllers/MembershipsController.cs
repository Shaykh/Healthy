using Asp.Versioning;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Infrastructure.Authorization;
using Healthy.Shared.Web;
using Healthy.Shared.Web.Idempotency;
using Healthy.Staff.Api.Contracts;
using Healthy.Staff.Application.Commands.AcceptInvitation;
using Healthy.Staff.Application.Commands.InviteMember;
using Healthy.Staff.Application.Commands.RevokeMembership;
using Healthy.Staff.Application.Commands.UpdateMemberRoles;
using Healthy.Staff.Application.DTOs;
using Healthy.Staff.Application.Queries.GetInvitation;
using Healthy.Staff.Application.Queries.ListMembers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Healthy.Staff.Api.Controllers;

/// <summary>
/// Appartenances de l'établissement actif et invitations (<c>x-service: Staff</c>). Les routes d'établissement (POL-111) portent l'ABAC <c>active-establishment</c>
/// dans le handler ; les invitations (POL-140) sont <c>self</c> : l'adresse du compte doit être celle de l'invitation (le jeton seul ne suffit pas).
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}")]
public sealed class MembershipsController : ControllerBase
{
    /// <summary>Membres et invitations de l'établissement actif (<c>listMembers</c>).</summary>
    [HttpGet("memberships")]
    [Authorize(Policy = Policies.ManageEstablishment)]
    [ProducesResponseType(typeof(IReadOnlyList<MembershipResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromServices] IQueryHandler<ListMembersQuery, Result<IReadOnlyList<MembershipResponse>>> handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new ListMembersQuery(), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Ok(result.Value);
    }

    /// <summary>Invite un professionnel (<c>inviteMember</c>).</summary>
    [HttpPost("memberships")]
    [Idempotent]
    [Authorize(Policy = Policies.ManageEstablishment)]
    [ProducesResponseType(typeof(MembershipResponse), StatusCodes.Status201Created)]
    public async Task<IActionResult> Invite(
        [FromServices] ICommandHandler<InviteMemberCommand, Result<MembershipResponse>> handler,
        [FromBody] MembershipRequest request,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new InviteMemberCommand(request.ProfessionalEmail ?? string.Empty, request.Roles ?? []), cancellationToken);
        if (result.IsFailure)
            return result.Error.ToObjectResult();

        var version = HttpContext.GetRequestedApiVersion()?.ToString() ?? "1.0";
        return Created($"/api/v{version}/memberships/{result.Value.Id}", result.Value);
    }

    /// <summary>Modifie les rôles d'un membre (<c>updateMemberRoles</c>).</summary>
    [HttpPut("memberships/{membershipId:guid}")]
    [Authorize(Policy = Policies.ManageEstablishment)]
    [ProducesResponseType(typeof(MembershipResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateRoles(
        [FromServices] ICommandHandler<UpdateMemberRolesCommand, Result<MembershipResponse>> handler,
        Guid membershipId,
        [FromBody] MembershipRolesRequest request,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new UpdateMemberRolesCommand(membershipId, request.Roles ?? []), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Ok(result.Value);
    }

    /// <summary>Retire un membre ou annule une invitation (<c>revokeMembership</c>).</summary>
    [HttpDelete("memberships/{membershipId:guid}")]
    [Authorize(Policy = Policies.ManageEstablishment)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Revoke(
        [FromServices] ICommandHandler<RevokeMembershipCommand, Result> handler, Guid membershipId, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new RevokeMembershipCommand(membershipId), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : NoContent();
    }

    /// <summary>Consulte une invitation par son jeton (<c>getInvitation</c>).</summary>
    [HttpGet("invitations/{token}")]
    [Authorize(Policy = Policies.ProfessionalSelf)]
    [ProducesResponseType(typeof(MembershipResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetInvitation(
        [FromServices] IQueryHandler<GetInvitationQuery, Result<MembershipResponse>> handler, string token, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new GetInvitationQuery(token), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Ok(result.Value);
    }

    /// <summary>Accepte une invitation (<c>acceptInvitation</c>).</summary>
    [HttpPost("invitations/{token}/accept")]
    [Idempotent]
    [Authorize(Policy = Policies.ProfessionalSelf)]
    [ProducesResponseType(typeof(MembershipResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> AcceptInvitation(
        [FromServices] ICommandHandler<AcceptInvitationCommand, Result<MembershipResponse>> handler, string token, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new AcceptInvitationCommand(token), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Ok(result.Value);
    }
}
