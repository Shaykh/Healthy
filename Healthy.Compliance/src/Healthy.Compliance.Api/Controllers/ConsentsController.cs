using Asp.Versioning;
using Healthy.Compliance.Application.Commands.GrantConsent;
using Healthy.Compliance.Application.Commands.RevokeConsent;
using Healthy.Compliance.Application.DTOs;
using Healthy.Compliance.Application.Queries.GetConsentRequirements;
using Healthy.Compliance.Application.Queries.ListMyConsents;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Infrastructure.Authorization;
using Healthy.Shared.Web;
using Healthy.Shared.Web.Idempotency;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Healthy.Compliance.Api.Controllers;

/// <summary>Consentements des patients (D4, RG-009) : textes en vigueur, historique, octroi et retrait.</summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/[controller]")]
[Route("api/v{version:apiVersion}/[controller]")]
public sealed class ConsentsController : ControllerBase
{
    /// <summary>Lit les textes et versions de consentement en vigueur (<c>getConsentRequirements</c>), anonyme (POL-100).</summary>
    [HttpGet("requirements")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ConsentRequirementsResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetRequirements(
        [FromServices] IQueryHandler<GetConsentRequirementsQuery, Result<ConsentRequirementsResponse>> handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new GetConsentRequirementsQuery(), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Ok(result.Value);
    }

    /// <summary>Liste l'historique des consentements du demandeur ou d'une personne à sa charge (<c>listMyConsents</c>, POL-120).</summary>
    [HttpGet("me")]
    [Authorize(Policy = Policies.PatientSelf)]
    [ProducesResponseType(typeof(ConsentsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ListMine(
        [FromServices] IQueryHandler<ListMyConsentsQuery, Result<ConsentsResponse>> handler,
        [FromQuery] Guid? patientId,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new ListMyConsentsQuery(patientId), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Ok(result.Value);
    }

    /// <summary>Accorde un consentement (<c>grantConsent</c>, POL-120) ; <c>Idempotency-Key</c> obligatoire.</summary>
    [HttpPost]
    [Idempotent]
    [Authorize(Policy = Policies.PatientSelf)]
    [ProducesResponseType(typeof(ConsentResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Grant(
        [FromServices] ICommandHandler<GrantConsentCommand, Result<ConsentResponse>> handler,
        [FromBody] GrantConsentRequest request,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new GrantConsentCommand(request.PatientId, request.Kind ?? string.Empty, request.Version ?? string.Empty), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : StatusCode(StatusCodes.Status201Created, result.Value);
    }

    /// <summary>Retire un consentement (<c>revokeConsent</c>, POL-120) ; la ligne est conservée.</summary>
    [HttpPost("{consentId:guid}/revoke")]
    [Authorize(Policy = Policies.PatientSelf)]
    [ProducesResponseType(typeof(ConsentResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Revoke(
        [FromServices] ICommandHandler<RevokeConsentCommand, Result<ConsentResponse>> handler,
        Guid consentId,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new RevokeConsentCommand(consentId), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Ok(result.Value);
    }
}

/// <summary>Corps de <c>grantConsent</c> (contrat : <c>ConsentInput</c>).</summary>
/// <param name="Kind">Nature du consentement.</param>
/// <param name="Version">Version du texte, qui doit être celle en vigueur.</param>
/// <param name="PatientId">Personne à charge concernée ; absent, le demandeur.</param>
public sealed record GrantConsentRequest(string? Kind, string? Version, Guid? PatientId);
