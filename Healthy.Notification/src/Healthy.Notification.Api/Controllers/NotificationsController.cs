using Asp.Versioning;
using Healthy.Notification.Application.Commands.MarkNotificationAsRead;
using Healthy.Notification.Application.DTOs;
using Healthy.Notification.Application.Queries.GetNotificationById;
using Healthy.Notification.Application.Queries.GetNotifications;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Pagination;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Infrastructure.Authorization;
using Healthy.Shared.Web;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Healthy.Notification.Api.Controllers;

/// <summary>
/// Controller for notifications (get by id, list by target, mark as read).
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/[controller]")]
[Route("api/v{version:apiVersion}/[controller]")]
[Authorize(Policy = Policies.RequireStaffMember)]
public sealed class NotificationsController : ControllerBase
{
    /// <summary>
    /// Gets a notification by ID.
    /// </summary>
    [HttpGet("{id}")]
    [ProducesResponseType(typeof(NotificationResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(
        [FromServices] IQueryHandler<GetNotificationByIdQuery, Result<NotificationResponse>> handler,
        Guid id,
        CancellationToken cancellationToken)
    {
        var query = new GetNotificationByIdQuery(id);
        var result = await handler.HandleAsync(query, cancellationToken);

        if (result.IsFailure)
            return result.Error.ToObjectResult();

        return Ok(result.Value);
    }

    /// <summary>
    /// Gets a paginated list of notifications for a target with optional filters.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<NotificationResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetList(
        [FromServices] IQueryHandler<GetNotificationsQuery, Result<PagedResult<NotificationResponse>>> handler,
        [FromQuery] Guid targetId,
        [FromQuery] string? targetType = null,
        [FromQuery] string? type = null,
        [FromQuery] bool? unreadOnly = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var query = new GetNotificationsQuery(targetId, targetType, type, unreadOnly, page, pageSize);
        var result = await handler.HandleAsync(query, cancellationToken);

        if (result.IsFailure)
            return result.Error.ToObjectResult();

        return Ok(result.Value);
    }

    /// <summary>
    /// Marks a notification as read.
    /// </summary>
    [HttpPatch("{id}/read")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> MarkAsRead(
        [FromServices] ICommandHandler<MarkNotificationAsReadCommand, Result> handler,
        Guid id,
        CancellationToken cancellationToken)
    {
        var command = new MarkNotificationAsReadCommand(id);
        var result = await handler.HandleAsync(command, cancellationToken);

        if (result.IsFailure)
            return result.Error.ToObjectResult();

        return NoContent();
    }

}
