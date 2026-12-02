using Healthy.Notification.Application.DTOs;
using NotificationEntity = Healthy.Notification.Domain.Entities.Notification;

namespace Healthy.Notification.Application.Mappings;

/// <summary>
/// Méthodes d'extension de conversion de l'entité <c>Notification</c> en DTO.
/// </summary>
public static class NotificationMappingExtensions
{
    public static NotificationResponse ToResponse(this NotificationEntity entity) =>
        new()
        {
            Id = entity.Id,
            TargetId = entity.TargetId,
            TargetType = entity.TargetType,
            Title = entity.Title,
            Body = entity.Body,
            Type = entity.Type,
            Source = entity.Source,
            RelatedEntityId = entity.RelatedEntityId,
            OccurredAt = entity.OccurredAt,
            ReadAt = entity.ReadAt,
            CreatedAt = entity.CreatedAt
        };
}
