using Asp.Versioning;
using Healthy.Notification.Application.Commands.MarkNotificationRead;
using Healthy.Notification.Application.DTOs;
using Healthy.Notification.Application.Queries.ListMyNotifications;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Infrastructure.Authorization;
using Healthy.Shared.Web;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Healthy.Notification.Api.Controllers;

/// <summary>Notifications de l'application de l'utilisateur connecté (<c>x-service: Notification</c>, US-046).</summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/notifications")]
public sealed class NotificationsController : ControllerBase
{
    /// <summary><c>listMyNotifications</c> : de la plus récente à la plus ancienne.</summary>
    [HttpGet]
    [Authorize(Policy = Policies.AuthenticatedSelf)]
    [ProducesResponseType(typeof(PagedAppNotificationsResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromServices] IQueryHandler<ListMyNotificationsQuery, Result<PagedAppNotificationsResponse>> handler,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await handler.HandleAsync(new ListMyNotificationsQuery(page, pageSize), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : Ok(result.Value);
    }

    /// <summary><c>markNotificationRead</c> : <c>404 notification.not_found</c> hors de la portée de l'utilisateur.</summary>
    [HttpPatch("{notificationId:guid}/read")]
    [Authorize(Policy = Policies.AuthenticatedSelf)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> MarkRead(
        [FromServices] ICommandHandler<MarkNotificationReadCommand, Result> handler,
        Guid notificationId,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(new MarkNotificationReadCommand(notificationId), cancellationToken);
        return result.IsFailure ? result.Error.ToObjectResult() : NoContent();
    }
}
