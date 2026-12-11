namespace Healthy.Shared.IntegrationEvents.Staff;

/// <summary>
/// Publié (<c>staff.professional-suspended</c>) lorsqu'un professionnel est suspendu (RG-015, D10). Consommé par Directory (retrait de la publication),
/// puis par Appointment, Payment et Notification aux itérations suivantes.
/// </summary>
[EventClassification(DataClassification.Internal)]
public sealed record ProfessionalSuspendedIntegrationEvent : IntegrationEvent
{
    /// <summary>Identifiant du professionnel.</summary>
    public Guid ProfessionalId { get; init; }
    /// <summary>Motif de la suspension.</summary>
    public string Reason { get; init; } = string.Empty;
    /// <summary>Fin prévue de la suspension, ou <see langword="null"/> si elle n'a pas de terme.</summary>
    public DateTime? Until { get; init; }
    /// <summary>Indique si les rendez-vous à venir doivent être annulés (US-014 critère 2).</summary>
    public bool CancelUpcomingAppointments { get; init; }
}
