using Healthy.Shared.Domain.Common;

namespace Healthy.Notification.Domain.Entities;

/// <summary>
/// Entité représentant une notification (par exemple issue d'un événement d'intégration) destinée à une cible (patient, membre du personnel, etc.).
/// </summary>
public sealed class Notification : Entity
{
    public Guid TargetId { get; private set; }
    public string TargetType { get; private set; } = string.Empty; // e.g. "Patient", "Staff"
    public string Title { get; private set; } = string.Empty;
    public string Body { get; private set; } = string.Empty;
    public string Type { get; private set; } = string.Empty; // e.g. "InvoiceCreated", "AppointmentCancelled"
    public string Source { get; private set; } = string.Empty; // e.g. "Billing", "Appointment"
    public Guid? RelatedEntityId { get; private set; }
    public DateTime OccurredAt { get; private set; }
    public DateTime? ReadAt { get; private set; }

    /// <summary>
    /// Identifiant (<c>EventId</c>) de l'événement d'intégration à l'origine de la notification : clé d'idempotence métier (D1).
    /// Nul pour l'historique antérieur à l'itération 02 et pour les notifications créées sans événement.
    /// </summary>
    public Guid? SourceEventId { get; private set; }

    private Notification()
    {
    }

    private Notification(
        Guid id,
        Guid targetId,
        string targetType,
        string title,
        string body,
        string type,
        string source,
        Guid? relatedEntityId,
        DateTime occurredAt,
        Guid? sourceEventId)
    {
        Id = id;
        TargetId = targetId;
        TargetType = targetType;
        Title = title;
        Body = body;
        Type = type;
        Source = source;
        RelatedEntityId = relatedEntityId;
        OccurredAt = occurredAt;
        SourceEventId = sourceEventId;
    }

    public static Notification Create(
        Guid targetId,
        string targetType,
        string title,
        string body,
        string type,
        string source,
        Guid? relatedEntityId,
        DateTime? occurredAt = null,
        Guid? sourceEventId = null)
    {
        return new Notification(
            Guid.NewGuid(),
            targetId,
            targetType.Trim(),
            title.Trim(),
            body?.Trim() ?? string.Empty,
            type.Trim(),
            source.Trim(),
            relatedEntityId,
            occurredAt ?? DateTime.UtcNow,
            sourceEventId);
    }

    public void MarkAsRead()
    {
        ReadAt = DateTime.UtcNow;
        UpdatedAt = DateTime.UtcNow;
    }
}
