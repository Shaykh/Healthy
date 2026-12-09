namespace Healthy.Shared.IntegrationEvents.Directory;

/// <summary>
/// Publié (<c>directory.establishment-suspended</c>) à la suspension d'un établissement (RG-015). Consommé par Notification, puis par Appointment
/// (itération 16) et Payment (itération 17). L'établissement est celui de l'enveloppe.
/// </summary>
[EventClassification(DataClassification.Internal)]
public sealed record EstablishmentSuspendedIntegrationEvent : IntegrationEvent
{
    /// <summary>Nom public de l'établissement.</summary>
    public string Name { get; init; } = string.Empty;
    /// <summary>Motif de la suspension.</summary>
    public string Reason { get; init; } = string.Empty;
    /// <summary>Fin prévue de la suspension, ou <see langword="null"/>.</summary>
    public DateTime? Until { get; init; }
    /// <summary>Indique si les rendez-vous à venir doivent être annulés et remboursés (US-014 critère 2).</summary>
    public bool CancelUpcomingAppointments { get; init; }
}
