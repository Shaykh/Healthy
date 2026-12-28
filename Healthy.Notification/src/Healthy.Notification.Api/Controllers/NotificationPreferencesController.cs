using Asp.Versioning;
using Healthy.Notification.Application.Commands.UpdateMyNotificationPreferences;
using Healthy.Notification.Application.DTOs;
using Healthy.Notification.Application.Queries.GetMyNotificationPreferences;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Infrastructure.Authorization;
using Healthy.Shared.Web;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Healthy.Notification.Api.Controllers;

/// <summary>Corps de <c>updateMyNotificationPreferences</c> ; un champ absent donne <c>400 notification.invalid_preferences</c>.</summary>
/// <param name="Reminders">Rappels de rendez-vous.</param>
/// <param name="Email">E-mails (enregistré sans effet tant qu'aucun e-mail patient n'existe).</param>
public sealed record NotificationPreferencesRequest(bool? Reminders, bool? Email);

/// <summary>Préférences de notification du patient connecté (US-045, RG-049).</summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/notification-preferences/me")]
public sealed class NotificationPreferencesController : ControllerBase
{
    /// <summary><c>getMyNotificationPreferences</c>.</summary>
    [HttpGet]
    [Authorize(Policy = Policies.PatientSelf)]
    [ProducesResponseType(typeof(NotificationPreferencesResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(
        [FromServices] IQueryHandler<GetMyNotificationPreferencesQuery, Result<NotificationPreferencesResponse>> handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new GetMyNotificationPreferencesQuery(), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Ok(result.Value);
    }

    /// <summary><c>updateMyNotificationPreferences</c>. Les SMS de confirmation, d'annulation, de déplacement et d'offre ne se désactivent pas (RG-049).</summary>
    [HttpPut]
    [Authorize(Policy = Policies.PatientSelf)]
    [ProducesResponseType(typeof(NotificationPreferencesResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Update(
        [FromServices] ICommandHandler<UpdateMyNotificationPreferencesCommand, Result<NotificationPreferencesResponse>> handler,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] NotificationPreferencesRequest? request,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new UpdateMyNotificationPreferencesCommand(request?.Reminders, request?.Email), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Ok(result.Value);
    }
}
