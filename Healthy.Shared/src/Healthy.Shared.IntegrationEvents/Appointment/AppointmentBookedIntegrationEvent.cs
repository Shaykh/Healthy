namespace Healthy.Shared.IntegrationEvents.Appointment;

/// <summary>
/// Publié (<c>appointment.booked</c>) à la réservation d'un rendez-vous de la plateforme (itération 16, D3). Consommé par Notification (SMS de confirmation, rappels planifiés,
/// notification de l'application) puis par Billing (itération 18). Aucun téléphone, motif, spécialité ni nom : seulement des identifiants, le code court et des valeurs d'agenda.
/// L'établissement est celui de l'enveloppe.
/// </summary>
[EventClassification(DataClassification.Personal)]
public sealed record AppointmentBookedIntegrationEvent : IntegrationEvent
{
    /// <summary>Identifiant du rendez-vous.</summary>
    public Guid AppointmentId { get; init; }
    /// <summary>Code court du rendez-vous, affiché au patient et à l'agenda.</summary>
    public string Code { get; init; } = string.Empty;
    /// <summary>Patient concerné (la personne à charge pour un proche).</summary>
    public Guid PatientId { get; init; }
    /// <summary>Patient qui a réservé : destinataire des SMS (RG-039) ; égal à <see cref="PatientId"/> pour soi.</summary>
    public Guid BookedByPatientId { get; init; }
    /// <summary>Praticien.</summary>
    public Guid ProfessionalId { get; init; }
    /// <summary>Site.</summary>
    public Guid SiteId { get; init; }
    /// <summary>Acte (identifiant, jamais son libellé).</summary>
    public Guid ActId { get; init; }
    /// <summary>Début du rendez-vous (UTC).</summary>
    public DateTime Start { get; init; }
    /// <summary>Mode de paiement : <c>on_site</c> (<c>online</c> à partir de l'itération 17).</summary>
    public string PaymentMode { get; init; } = string.Empty;
    /// <summary>Tarif de l'acte en francs CFA.</summary>
    public int AmountXof { get; init; }
}
