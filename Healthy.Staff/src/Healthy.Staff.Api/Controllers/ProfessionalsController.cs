using Asp.Versioning;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Pagination;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Infrastructure.Authorization;
using Healthy.Shared.Web;
using Healthy.Staff.Api.Contracts;
using Healthy.Staff.Application.Commands.RejectProfessional;
using Healthy.Staff.Application.Commands.SubmitProfessionalForVerification;
using Healthy.Staff.Application.Commands.SuspendProfessional;
using Healthy.Staff.Application.Commands.UpdateMyProfessionalProfile;
using Healthy.Staff.Application.Commands.VerifyProfessional;
using Healthy.Staff.Application.DTOs;
using Healthy.Staff.Application.Queries.AdminSearchProfessionals;
using Healthy.Staff.Application.Queries.GetMyProfessionalProfile;
using Healthy.Staff.Application.Queries.GetProfessionalForVerification;
using Healthy.Staff.Application.Queries.ListPendingProfessionalVerifications;
using Healthy.Staff.Application.Queries.SupportSearchProfessionals;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Healthy.Staff.Api.Controllers;

/// <summary>
/// Profil du professionnel, vérification, suspension et recherche du support (<c>x-service: Staff</c>). Le profil est <c>self</c> (POL-140, clé <c>sub</c> du jeton) ;
/// la vérification (POL-190), la suspension (POL-192) et le support (POL-193) n'ont pas d'établissement actif.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}")]
public sealed class ProfessionalsController : ControllerBase
{
    /// <summary>Profil du professionnel connecté (<c>getMyProfessionalProfile</c>).</summary>
    [HttpGet("professionals/me")]
    [Authorize(Policy = Policies.ProfessionalSelf)]
    [ProducesResponseType(typeof(ProfessionalResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMine(
        [FromServices] IQueryHandler<GetMyProfessionalProfileQuery, Result<ProfessionalResponse>> handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new GetMyProfessionalProfileQuery(), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Ok(result.Value);
    }

    /// <summary>Crée ou modifie son profil (<c>updateMyProfessionalProfile</c>).</summary>
    [HttpPut("professionals/me")]
    [Authorize(Policy = Policies.ProfessionalSelf)]
    [ProducesResponseType(typeof(ProfessionalResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateMine(
        [FromServices] ICommandHandler<UpdateMyProfessionalProfileCommand, Result<ProfessionalResponse>> handler,
        [FromBody] ProfessionalProfileRequest request,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(
            new UpdateMyProfessionalProfileCommand(
                request.FirstName ?? string.Empty, request.LastName ?? string.Empty, request.Gender, request.Profession ?? string.Empty,
                request.SpecialtyCodes ?? [], request.OrderNumber, request.Bio),
            cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Ok(result.Value);
    }

    /// <summary>Soumet son dossier à la vérification (<c>submitProfessionalForVerification</c>).</summary>
    [HttpPost("professionals/me/submit")]
    [Authorize(Policy = Policies.ProfessionalSelf)]
    [ProducesResponseType(typeof(ProfessionalResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Submit(
        [FromServices] ICommandHandler<SubmitProfessionalForVerificationCommand, Result<ProfessionalResponse>> handler, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new SubmitProfessionalForVerificationCommand(), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Ok(result.Value);
    }

    /// <summary>Vérifie un professionnel (<c>verifyProfessional</c>).</summary>
    [HttpPost("professionals/{professionalId:guid}/verify")]
    [Authorize(Policy = Policies.VerifyAccounts)]
    [ProducesResponseType(typeof(ProfessionalResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Verify(
        [FromServices] ICommandHandler<VerifyProfessionalCommand, Result<ProfessionalResponse>> handler, Guid professionalId, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new VerifyProfessionalCommand(professionalId), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Ok(result.Value);
    }

    /// <summary>Refuse la vérification d'un professionnel (<c>rejectProfessional</c>).</summary>
    [HttpPost("professionals/{professionalId:guid}/reject")]
    [Authorize(Policy = Policies.VerifyAccounts)]
    [ProducesResponseType(typeof(ProfessionalResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Reject(
        [FromServices] ICommandHandler<RejectProfessionalCommand, Result<ProfessionalResponse>> handler,
        Guid professionalId,
        [FromBody] RejectionRequest request,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new RejectProfessionalCommand(professionalId, request.Reason), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Ok(result.Value);
    }

    /// <summary>Suspend un professionnel (<c>suspendProfessional</c>).</summary>
    [HttpPost("professionals/{professionalId:guid}/suspend")]
    [Authorize(Policy = Policies.AdministerPlatform)]
    [ProducesResponseType(typeof(ProfessionalResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Suspend(
        [FromServices] ICommandHandler<SuspendProfessionalCommand, Result<ProfessionalResponse>> handler,
        Guid professionalId,
        [FromBody] SuspensionRequest request,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(
            new SuspendProfessionalCommand(professionalId, request.Reason, request.Until, request.CancelUpcomingAppointments), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Ok(result.Value);
    }

    /// <summary>File des professionnels à vérifier (<c>listPendingProfessionalVerifications</c>).</summary>
    [HttpGet("verifications/professionals")]
    [Authorize(Policy = Policies.VerifyAccounts)]
    [ProducesResponseType(typeof(PagedResult<VerificationSummaryResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListPending(
        [FromServices] IQueryHandler<ListPendingProfessionalVerificationsQuery, Result<PagedResult<VerificationSummaryResponse>>> handler,
        CancellationToken cancellationToken,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        var result = await handler.HandleAsync(new ListPendingProfessionalVerificationsQuery(page, pageSize), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Ok(result.Value);
    }

    /// <summary>Dossier d'un professionnel pour vérification (<c>getProfessionalForVerification</c>).</summary>
    [HttpGet("verifications/professionals/{professionalId:guid}")]
    [Authorize(Policy = Policies.VerifyAccounts)]
    [ProducesResponseType(typeof(ProfessionalResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetForVerification(
        [FromServices] IQueryHandler<GetProfessionalForVerificationQuery, Result<ProfessionalResponse>> handler, Guid professionalId, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new GetProfessionalForVerificationQuery(professionalId), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Ok(result.Value);
    }

    /// <summary>Recherche d'un compte professionnel par adresse e-mail (<c>supportSearchProfessionals</c>, consultation journalisée).</summary>
    [HttpGet("support/professionals")]
    [Authorize(Policy = Policies.SupportAccounts)]
    [ProducesResponseType(typeof(IReadOnlyList<SupportProfessionalAccountResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> SupportSearch(
        [FromServices] IQueryHandler<SupportSearchProfessionalsQuery, Result<IReadOnlyList<SupportProfessionalAccountResponse>>> handler,
        [FromQuery] string? email,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new SupportSearchProfessionalsQuery(email ?? string.Empty), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Ok(result.Value);
    }

    /// <summary>Recherche d'un professionnel par nom ou e-mail, quel que soit son statut (<c>adminSearchProfessionals</c>, POL-192, RCT-12-20) ; aucune entrée au journal d'audit.</summary>
    [HttpGet("admin/professionals")]
    [Authorize(Policy = Policies.AdministerPlatform)]
    [ProducesResponseType(typeof(IReadOnlyList<AdminProfessionalSummaryResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> AdminSearch(
        [FromServices] IQueryHandler<AdminSearchProfessionalsQuery, Result<IReadOnlyList<AdminProfessionalSummaryResponse>>> handler,
        [FromQuery] string? q,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new AdminSearchProfessionalsQuery(q ?? string.Empty), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Ok(result.Value);
    }
}
