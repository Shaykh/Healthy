using Healthy.Notification.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Notification.Application.Queries.GetNotificationById;

/// <summary>
/// Requête d'obtention d'une notification par son identifiant.
/// </summary>
public sealed record GetNotificationByIdQuery(Guid Id) : IQuery<Result<NotificationResponse>>;
