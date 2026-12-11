using Asp.Versioning;
using Healthy.Directory.Api.Contracts;
using Healthy.Directory.Application.Commands.AddSite;
using Healthy.Directory.Application.Commands.CreateEstablishment;
using Healthy.Directory.Application.Commands.RejectEstablishment;
using Healthy.Directory.Application.Commands.SubmitEstablishment;
using Healthy.Directory.Application.Commands.SuspendEstablishment;
using Healthy.Directory.Application.Commands.UpdateEstablishment;
using Healthy.Directory.Application.Commands.UpdateEstablishmentSettings;
using Healthy.Directory.Application.Commands.VerifyEstablishment;
using Healthy.Directory.Application.DTOs;
using Healthy.Directory.Application.Queries.GetEstablishment;
using Healthy.Directory.Application.Queries.GetEstablishmentSettings;
using Healthy.Directory.Application.Queries.GetMyEstablishments;
using Healthy.Directory.Application.Queries.ListSites;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Infrastructure.Authorization;
using Healthy.Shared.Infrastructure.Establishments;
using Healthy.Shared.Web;
using Healthy.Shared.Web.Idempotency;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Healthy.Directory.Api.Controllers;

/// <summary>
/// Établissements, sites, paramètres et décisions d'administration (<c>x-service: Directory</c>). Les routes de l'établissement actif (POL-111) portent le
/// contrôle ABAC <c>active-establishment</c> dans le handler (<c>IAccessGuard</c>, <c>404</c> hors portée) ; les décisions de vérification (POL-190) et de
/// suspension (POL-192) n'ont pas d'établissement actif : le handler pose le contexte de la cible.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/establishments")]
public sealed class EstablishmentsController : ControllerBase
{
    /// <summary>Crée un établissement en brouillon (<c>createEstablishment</c>).</summary>
    [HttpPost]
    [Idempotent]
    [Authorize(Policy = Policies.CreateEstablishment)]
    [ProducesResponseType(typeof(EstablishmentResponse), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(
        [FromServices] ICommandHandler<CreateEstablishmentCommand, Result<EstablishmentResponse>> handler,
        [FromBody] EstablishmentRequest request,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new CreateEstablishmentCommand(request.Name ?? string.Empty, request.Kind ?? string.Empty, request.LegalId, request.Phone), cancellationToken);
        if (result.IsFailure)
            return result.Error.ToObjectResult();

        var version = HttpContext.GetRequestedApiVersion()?.ToString() ?? "1.0";
        return Created($"/api/v{version}/establishments/{result.Value.Id}", result.Value);
    }

    /// <summary>Établissements de l'utilisateur (<c>getMyEstablishments</c>), d'après son claim <c>establishments</c>.</summary>
    [HttpGet("mine")]
    [Authorize(Policy = Policies.CreateEstablishment)]
    [ProducesResponseType(typeof(IReadOnlyList<EstablishmentSummaryResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMine(
        [FromServices] IQueryHandler<GetMyEstablishmentsQuery, Result<IReadOnlyList<EstablishmentSummaryResponse>>> handler,
        CancellationToken cancellationToken)
    {
        var ids = EstablishmentClaims.GetMemberships(User).Select(m => m.Id).ToList();
        var result = await handler.HandleAsync(new GetMyEstablishmentsQuery(ids), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Ok(result.Value);
    }

    /// <summary>Établissement actif (<c>getEstablishment</c>).</summary>
    [HttpGet("{establishmentId:guid}")]
    [Authorize(Policy = Policies.ManageEstablishment)]
    [ProducesResponseType(typeof(EstablishmentResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(
        [FromServices] IQueryHandler<GetEstablishmentQuery, Result<EstablishmentResponse>> handler,
        Guid establishmentId,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new GetEstablishmentQuery(establishmentId), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Ok(result.Value);
    }

    /// <summary>Modifie l'établissement actif (<c>updateEstablishment</c>).</summary>
    [HttpPut("{establishmentId:guid}")]
    [Authorize(Policy = Policies.ManageEstablishment)]
    [ProducesResponseType(typeof(EstablishmentResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Update(
        [FromServices] ICommandHandler<UpdateEstablishmentCommand, Result<EstablishmentResponse>> handler,
        Guid establishmentId,
        [FromBody] EstablishmentRequest request,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(
            new UpdateEstablishmentCommand(establishmentId, request.Name ?? string.Empty, request.Kind ?? string.Empty, request.LegalId, request.Phone), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Ok(result.Value);
    }

    /// <summary>Soumet l'établissement actif à la vérification (<c>submitEstablishmentForVerification</c>).</summary>
    [HttpPost("{establishmentId:guid}/submit")]
    [Authorize(Policy = Policies.ManageEstablishment)]
    [ProducesResponseType(typeof(EstablishmentResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Submit(
        [FromServices] ICommandHandler<SubmitEstablishmentCommand, Result<EstablishmentResponse>> handler,
        Guid establishmentId,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new SubmitEstablishmentCommand(establishmentId), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Ok(result.Value);
    }

    /// <summary>Sites de l'établissement actif (<c>listSites</c>).</summary>
    [HttpGet("{establishmentId:guid}/sites")]
    [Authorize(Policy = Policies.ManageEstablishment)]
    [ProducesResponseType(typeof(IReadOnlyList<SiteResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListSites(
        [FromServices] IQueryHandler<ListSitesQuery, Result<IReadOnlyList<SiteResponse>>> handler,
        Guid establishmentId,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new ListSitesQuery(establishmentId), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Ok(result.Value);
    }

    /// <summary>Ajoute un site à l'établissement actif (<c>addSite</c>).</summary>
    [HttpPost("{establishmentId:guid}/sites")]
    [Idempotent]
    [Authorize(Policy = Policies.ManageEstablishment)]
    [ProducesResponseType(typeof(SiteResponse), StatusCodes.Status201Created)]
    public async Task<IActionResult> AddSite(
        [FromServices] ICommandHandler<AddSiteCommand, Result<SiteResponse>> handler,
        Guid establishmentId,
        [FromBody] SiteRequest request,
        CancellationToken cancellationToken)
    {
        var openingHours = request.OpeningHours is { ValueKind: not (System.Text.Json.JsonValueKind.Null or System.Text.Json.JsonValueKind.Undefined) } hours
            ? hours.GetRawText()
            : null;
        var command = new AddSiteCommand(
            establishmentId, request.Name ?? string.Empty, request.CommuneCode ?? string.Empty, request.NeighbourhoodCode, request.AddressLine, request.Landmark,
            request.Location?.Latitude, request.Location?.Longitude, openingHours);
        var result = await handler.HandleAsync(command, cancellationToken);
        if (result.IsFailure)
            return result.Error.ToObjectResult();

        var version = HttpContext.GetRequestedApiVersion()?.ToString() ?? "1.0";
        return Created($"/api/v{version}/establishments/{establishmentId}/sites", result.Value);
    }

    /// <summary>Paramètres en vigueur de l'établissement actif (<c>getEstablishmentSettings</c>).</summary>
    [HttpGet("{establishmentId:guid}/settings")]
    [Authorize(Policy = Policies.ManageEstablishment)]
    [ProducesResponseType(typeof(EstablishmentSettingsResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSettings(
        [FromServices] IQueryHandler<GetEstablishmentSettingsQuery, Result<EstablishmentSettingsResponse>> handler,
        Guid establishmentId,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new GetEstablishmentSettingsQuery(establishmentId), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Ok(result.Value);
    }

    /// <summary>Modifie les paramètres de l'établissement actif (<c>updateEstablishmentSettings</c>) ; crée une version.</summary>
    [HttpPut("{establishmentId:guid}/settings")]
    [Authorize(Policy = Policies.ManageEstablishment)]
    [ProducesResponseType(typeof(EstablishmentSettingsResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateSettings(
        [FromServices] ICommandHandler<UpdateEstablishmentSettingsCommand, Result<EstablishmentSettingsResponse>> handler,
        Guid establishmentId,
        [FromBody] SettingsRequest request,
        CancellationToken cancellationToken)
    {
        var command = new UpdateEstablishmentSettingsCommand(
            establishmentId, request.BookingHorizonDays, request.MinimumNoticeHours, request.FreeCancellationHours, request.OnSitePaymentAllowed,
            request.DepositPercent, request.Reminders);
        var result = await handler.HandleAsync(command, cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Ok(result.Value);
    }

    /// <summary>Valide un établissement, ou lève sa suspension (<c>verifyEstablishment</c>).</summary>
    [HttpPost("{establishmentId:guid}/verify")]
    [Authorize(Policy = Policies.VerifyAccounts)]
    [ProducesResponseType(typeof(EstablishmentResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Verify(
        [FromServices] ICommandHandler<VerifyEstablishmentCommand, Result<EstablishmentResponse>> handler,
        Guid establishmentId,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new VerifyEstablishmentCommand(establishmentId), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Ok(result.Value);
    }

    /// <summary>Refuse un établissement avec un motif (<c>rejectEstablishment</c>).</summary>
    [HttpPost("{establishmentId:guid}/reject")]
    [Authorize(Policy = Policies.VerifyAccounts)]
    [ProducesResponseType(typeof(EstablishmentResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Reject(
        [FromServices] ICommandHandler<RejectEstablishmentCommand, Result<EstablishmentResponse>> handler,
        Guid establishmentId,
        [FromBody] RejectionRequest request,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new RejectEstablishmentCommand(establishmentId, request.Reason), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Ok(result.Value);
    }

    /// <summary>Suspend un établissement (<c>suspendEstablishment</c>).</summary>
    [HttpPost("{establishmentId:guid}/suspend")]
    [Authorize(Policy = Policies.AdministerPlatform)]
    [ProducesResponseType(typeof(EstablishmentResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Suspend(
        [FromServices] ICommandHandler<SuspendEstablishmentCommand, Result<EstablishmentResponse>> handler,
        Guid establishmentId,
        [FromBody] SuspensionRequest request,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(
            new SuspendEstablishmentCommand(establishmentId, request.Reason, request.Until, request.CancelUpcomingAppointments), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Ok(result.Value);
    }
}
