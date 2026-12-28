using Healthy.Shared.Domain.Common;

namespace Healthy.Notification.Domain.Entities;

/// <summary>
/// Notification de l'application (<c>app_notifications</c>, US-046) : même contenu que le SMS envoyé (ou texte propre pour les natures sans SMS), pour le patient destinataire (le responsable pour une personne à charge).
/// Sous portée patient (RLS et filtre global).
/// </summary>
public sealed class AppNotification : Entity, IPatientScoped
{
    private AppNotification()
    {
    }

    /// <summary>Patient destinataire.</summary>
    public Guid PatientId { get; private set; }

    /// <summary>Envoi planifié à l'origine (clé d'idempotence).</summary>
    public Guid ScheduledNotificationId { get; private set; }

    /// <summary>Nature (<c>Notification.kind</c> du contrat).</summary>
    public string Kind { get; private set; } = string.Empty;

    /// <summary>Titre.</summary>
    public string Title { get; private set; } = string.Empty;

    /// <summary>Texte, identique au SMS.</summary>
    public string Body { get; private set; } = string.Empty;

    /// <summary>Rendez-vous concerné ; nul pour une offre.</summary>
    public Guid? AppointmentId { get; private set; }

    /// <summary>Offre de liste d'attente ; nulle hors offre.</summary>
    public Guid? WaitlistOfferId { get; private set; }

    /// <summary>Date (UTC) de l'envoi.</summary>
    public DateTime OccurredAt { get; private set; }

    /// <summary>Date (UTC) de lecture.</summary>
    public DateTime? ReadAt { get; private set; }

    /// <summary>Crée la notification d'un SMS envoyé.</summary>
    public static AppNotification Create(
        Guid patientId, Guid scheduledNotificationId, string kind, string title, string body, DateTime occurredAt, Guid? appointmentId, Guid? waitlistOfferId) => new()
        {
            PatientId = patientId,
            ScheduledNotificationId = scheduledNotificationId,
            Kind = kind,
            Title = title,
            Body = body,
            OccurredAt = occurredAt,
            AppointmentId = appointmentId,
            WaitlistOfferId = waitlistOfferId
        };

    /// <summary>Marque la notification lue ; sans effet si elle l'est déjà.</summary>
    public void MarkRead(DateTime now)
    {
        ReadAt ??= now;
        UpdatedAt = now;
    }
}
