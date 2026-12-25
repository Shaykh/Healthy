using Healthy.Notification.Domain.Scheduling;
using Healthy.Shared.Domain.Common;

namespace Healthy.Notification.Domain.Entities;

/// <summary>
/// SMS à envoyer (<c>scheduled_notifications</c>, DAT § 7, D11) : confirmation, rappel, annulation, déplacement ou offre de liste d'attente. Ne contient <b>aucun texte</b> :
/// les gabarits sont rendus à l'envoi. Table transverse (la tâche périodique la lit sans contexte), hors RLS et jamais exposée par l'API.
/// </summary>
public sealed class ScheduledNotification : Entity
{
    private ScheduledNotification()
    {
    }

    /// <summary>Patient qui reçoit le SMS (le responsable pour une personne à charge, RG-039).</summary>
    public Guid RecipientPatientId { get; private set; }

    /// <summary>Nature (<see cref="NotificationKinds"/>).</summary>
    public string Kind { get; private set; } = string.Empty;

    /// <summary>Rendez-vous concerné ; nul pour une offre.</summary>
    public Guid? AppointmentId { get; private set; }

    /// <summary>Offre de liste d'attente ; nulle hors offre.</summary>
    public Guid? WaitlistOfferId { get; private set; }

    /// <summary>Échéance (UTC).</summary>
    public DateTime DueAt { get; private set; }

    /// <summary>Statut (<see cref="ScheduledStatus"/>).</summary>
    public string Status { get; private set; } = ScheduledStatus.Scheduled;

    /// <summary>Nombre d'essais d'envoi.</summary>
    public int Attempts { get; private set; }

    /// <summary>Date (UTC) à partir de laquelle un essai est permis (échéance, puis reprise ou bail de traitement).</summary>
    public DateTime NextAttemptAt { get; private set; }

    /// <summary>Date (UTC) de l'envoi réussi.</summary>
    public DateTime? SentAt { get; private set; }

    /// <summary>Code court du rendez-vous ; vide pour une offre.</summary>
    public string Code { get; private set; } = string.Empty;

    /// <summary>Praticien.</summary>
    public Guid ProfessionalId { get; private set; }

    /// <summary>Site.</summary>
    public Guid SiteId { get; private set; }

    /// <summary>Début du rendez-vous ou du créneau offert (UTC).</summary>
    public DateTime Start { get; private set; }

    /// <summary>Échéance de l'offre (UTC) ; nulle hors offre.</summary>
    public DateTime? ExpiresAt { get; private set; }

    /// <summary>Crée un envoi planifié à l'échéance donnée.</summary>
    public static ScheduledNotification Create(
        string kind, Guid recipientPatientId, DateTime dueAt, Guid professionalId, Guid siteId, DateTime start,
        Guid? appointmentId = null, string code = "", Guid? waitlistOfferId = null, DateTime? expiresAt = null) => new()
        {
            Kind = kind,
            RecipientPatientId = recipientPatientId,
            DueAt = dueAt,
            NextAttemptAt = dueAt,
            ProfessionalId = professionalId,
            SiteId = siteId,
            Start = start,
            AppointmentId = appointmentId,
            Code = code,
            WaitlistOfferId = waitlistOfferId,
            ExpiresAt = expiresAt
        };

    /// <summary>Prend le bail de traitement jusqu'à <paramref name="until"/>.</summary>
    public void Lease(DateTime until) => NextAttemptAt = until;

    /// <summary>Marque l'envoi réussi.</summary>
    public void MarkSent(DateTime now)
    {
        Attempts++;
        Status = ScheduledStatus.Sent;
        SentAt = now;
        UpdatedAt = now;
    }

    /// <summary>Annule un envoi qui n'a pas eu lieu ; sans effet sur un envoi terminé.</summary>
    public void Cancel()
    {
        if (Status == ScheduledStatus.Scheduled)
        {
            Status = ScheduledStatus.Cancelled;
            UpdatedAt = DateTime.UtcNow;
        }
    }

    /// <summary>Remet à l'échéance un envoi annulé (déplacement revenant à une échéance déjà planifiée).</summary>
    public void Revive(Guid recipientPatientId, Guid professionalId, Guid siteId, DateTime start)
    {
        if (Status != ScheduledStatus.Cancelled)
            return;

        Status = ScheduledStatus.Scheduled;
        Attempts = 0;
        NextAttemptAt = DueAt;
        RecipientPatientId = recipientPatientId;
        ProfessionalId = professionalId;
        SiteId = siteId;
        Start = start;
        UpdatedAt = DateTime.UtcNow;
    }

    /// <summary>
    /// Enregistre un échec d'envoi : tant que les reprises de <paramref name="retryDelays"/> ne sont pas épuisées, l'envoi est replanifié ; au dernier essai, il est en échec.
    /// </summary>
    /// <returns><see langword="true"/> si l'échec est définitif.</returns>
    public bool RecordFailure(DateTime now, IReadOnlyList<TimeSpan> retryDelays)
    {
        Attempts++;
        UpdatedAt = now;
        if (Attempts > retryDelays.Count)
        {
            Status = ScheduledStatus.Failed;
            return true;
        }

        NextAttemptAt = now + retryDelays[Attempts - 1];
        return false;
    }
}
