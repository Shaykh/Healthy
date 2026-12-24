using Healthy.Shared.Domain.Common;

namespace Healthy.Notification.Domain.Entities;

/// <summary>
/// État d'un rendez-vous connu de Notification (identifiant : le rendez-vous) : rappels en vigueur à la réservation, début courant et annulation.
/// Il protège des livraisons dans le désordre (une annulation ou un déplacement reçu avant la réservation).
/// </summary>
public sealed class AppointmentSchedule : Entity
{
    private AppointmentSchedule()
    {
    }

    private AppointmentSchedule(Guid appointmentId) : base(appointmentId)
    {
    }

    /// <summary>Rappels de l'établissement en vigueur à la réservation (RG-083) ; vide tant que la réservation n'est pas reçue.</summary>
    public List<string> Reminders { get; private set; } = [];

    /// <summary>Début courant (UTC).</summary>
    public DateTime Start { get; private set; }

    /// <summary>Indique que le rendez-vous est annulé.</summary>
    public bool Cancelled { get; private set; }

    /// <summary>Date (UTC) de l'événement qui a produit l'état courant.</summary>
    public DateTime LastEventAt { get; private set; }

    /// <summary>Crée l'état d'un rendez-vous.</summary>
    public static AppointmentSchedule Create(Guid appointmentId, DateTime start, DateTime occurredAt) => new(appointmentId) { Start = start, LastEventAt = occurredAt };

    /// <summary>Enregistre les rappels en vigueur à la réservation.</summary>
    public void RecordReminders(IReadOnlyList<string> reminders) => Reminders = [.. reminders];

    /// <summary>Applique un déplacement ; ignoré si le rendez-vous est annulé ou si l'événement est plus ancien que l'état courant.</summary>
    public bool Reschedule(DateTime start, DateTime occurredAt)
    {
        if (Cancelled || occurredAt < LastEventAt)
            return false;

        Start = start;
        LastEventAt = occurredAt;
        UpdatedAt = DateTime.UtcNow;
        return true;
    }

    /// <summary>Annule (état terminal).</summary>
    public void Cancel(DateTime occurredAt)
    {
        Cancelled = true;
        if (occurredAt > LastEventAt)
            LastEventAt = occurredAt;
        UpdatedAt = DateTime.UtcNow;
    }
}
