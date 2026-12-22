using System.Globalization;
using Asp.Versioning;
using Healthy.Appointment.Application.DTOs;
using Healthy.Appointment.Application.Queries.GetAgenda;
using Healthy.Appointment.Application.Queries.GetAgendaResources;
using Healthy.Appointment.Domain.Agenda;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Infrastructure.Authorization;
using Healthy.Shared.Web;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Healthy.Appointment.Api.Controllers;

/// <summary>Agenda d'un ou plusieurs praticiens (<c>x-service: Appointment</c>, tag Agenda, POL-153). Les droits de l'agenda (<c>own-agenda</c>) sont contrôlés par le handler (D7).</summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/agenda")]
[Authorize(Policy = Policies.ReadAgenda)]
public sealed class AgendaController : ControllerBase
{
    /// <summary>
    /// Lit l'agenda de la période (<c>getAgenda</c> ; le paramètre <c>view</c> est indicatif, l'affichage appartient au client). Les paramètres sont liés en chaîne : un paramètre absent ou mal formé donne <c>400</c> <c>appointment.invalid_agenda_query</c>
    /// (et non l'erreur de liaison générique) ; <c>professionalIds</c> est une liste séparée par des virgules.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(AgendaResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(
        [FromServices] IQueryHandler<GetAgendaQuery, Result<AgendaResponse>> handler,
        [FromQuery] string? professionalIds,
        [FromQuery] string? siteId,
        [FromQuery] string? from,
        [FromQuery] string? to,
        CancellationToken cancellationToken)
    {
        if (!TryGuids(professionalIds, out var professionals) || !TryGuid(siteId, out var site) || !TryInstant(from, out var start) || !TryInstant(to, out var end))
            return AgendaErrors.InvalidAgendaQuery("A query parameter is malformed.").ToObjectResult();

        var result = await handler.HandleAsync(new GetAgendaQuery(professionals, site, start, end), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Ok(result.Value);
    }

    /// <summary>
    /// Sites, praticiens et actes de l'établissement actif pour les écrans de l'agenda (<c>getAgendaResources</c>, POL-153). <c>professionalId</c> (facultatif) limite les praticiens et actes
    /// à celui-ci ; un paramètre mal formé donne <c>400</c> <c>appointment.invalid_agenda_query</c>.
    /// </summary>
    [HttpGet("resources")]
    [ProducesResponseType(typeof(AgendaResourcesResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetResources(
        [FromServices] IQueryHandler<GetAgendaResourcesQuery, Result<AgendaResourcesResponse>> handler,
        [FromQuery] string? professionalId,
        CancellationToken cancellationToken)
    {
        if (!TryGuid(professionalId, out var professional))
            return AgendaErrors.InvalidAgendaQuery("The professionalId parameter is malformed.").ToObjectResult();

        var result = await handler.HandleAsync(new GetAgendaResourcesQuery(professional), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Ok(result.Value);
    }

    private static bool TryGuids(string? value, out IReadOnlyCollection<Guid>? parsed)
    {
        parsed = null;
        if (string.IsNullOrWhiteSpace(value))
            return true;

        var ids = new List<Guid>();
        foreach (var part in value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            if (!Guid.TryParse(part, out var id))
                return false;

            ids.Add(id);
        }

        parsed = ids.Count == 0 ? null : ids;
        return true;
    }

    private static bool TryGuid(string? value, out Guid? parsed)
    {
        parsed = null;
        if (string.IsNullOrWhiteSpace(value))
            return true;

        if (!Guid.TryParse(value, out var guid))
            return false;

        parsed = guid;
        return true;
    }

    private static bool TryInstant(string? value, out DateTime? parsed)
    {
        parsed = null;
        if (string.IsNullOrWhiteSpace(value))
            return true;

        if (!DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var instant))
            return false;

        parsed = instant.UtcDateTime;
        return true;
    }
}
