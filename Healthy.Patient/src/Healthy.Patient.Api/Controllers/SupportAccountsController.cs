using Asp.Versioning;
using Healthy.Patient.Api.Contracts;
using Healthy.Patient.Application.Accounts;
using Healthy.Patient.Application.Commands.SupportChangePatientPhone;
using Healthy.Patient.Application.Queries.SupportGetAccount;
using Healthy.Patient.Application.Queries.SupportSearchAccounts;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Pagination;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Infrastructure.Authorization;
using Healthy.Shared.Web;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Healthy.Patient.Api.Controllers;

/// <summary>
/// Comptes patients pour le support (<c>x-service: Patient</c>, POL-193, <c>x-abac: none</c>) : recherche par téléphone exact, fiche administrative et changement de numéro après vérification
/// d'identité (US-016, US-018, RG-019, RG-080). Données administratives seulement ; chaque action est journalisée.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/support/accounts")]
public sealed class SupportAccountsController : ControllerBase
{
    /// <summary>Recherche un compte par téléphone E.164 exact (<c>supportSearchAccounts</c>).</summary>
    [HttpGet]
    [Authorize(Policy = Policies.SupportAccounts)]
    [ProducesResponseType(typeof(PagedResult<PatientSummaryResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Search(
        [FromServices] IQueryHandler<SupportSearchAccountsQuery, Result<PagedResult<PatientSummaryResponse>>> handler,
        [FromQuery] string? phone,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await handler.HandleAsync(new SupportSearchAccountsQuery(phone ?? string.Empty, page, pageSize), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Ok(result.Value);
    }

    /// <summary>Fiche administrative d'un compte (<c>supportGetAccount</c>).</summary>
    [HttpGet("{patientId:guid}")]
    [Authorize(Policy = Policies.SupportAccounts)]
    [ProducesResponseType(typeof(SupportPatientAccountResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(
        [FromServices] IQueryHandler<SupportGetAccountQuery, Result<SupportPatientAccountResponse>> handler, Guid patientId, CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new SupportGetAccountQuery(patientId), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Ok(result.Value);
    }

    /// <summary>Change le numéro d'un patient après vérification d'identité (<c>supportChangePatientPhone</c>).</summary>
    [HttpPost("{patientId:guid}/phone")]
    [Authorize(Policy = Policies.SupportAccounts)]
    [ProducesResponseType(typeof(PatientProfileResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> ChangePhone(
        [FromServices] ICommandHandler<SupportChangePatientPhoneCommand, Result<PatientProfileResponse>> handler,
        Guid patientId,
        [FromBody] PhoneChangeRequest request,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(
            new SupportChangePatientPhoneCommand(patientId, request.NewPhone ?? string.Empty, request.IdentityCheck ?? string.Empty), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Ok(result.Value);
    }
}
