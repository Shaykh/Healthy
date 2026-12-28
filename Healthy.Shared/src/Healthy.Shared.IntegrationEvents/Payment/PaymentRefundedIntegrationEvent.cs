namespace Healthy.Shared.IntegrationEvents.Payment;

/// <summary>
/// Publié (<c>payment.refunded</c>) à l'aboutissement d'un remboursement, jamais à sa demande (itération 17, D12). Le motif saisi n'y figure jamais (D11).
/// </summary>
[EventClassification(DataClassification.Personal)]
public sealed record PaymentRefundedIntegrationEvent : IntegrationEvent
{
    /// <summary>Identifiant de la transaction.</summary>
    public Guid PaymentId { get; init; }
    /// <summary>Identifiant du remboursement.</summary>
    public Guid RefundId { get; init; }
    /// <summary>Identifiant du rendez-vous.</summary>
    public Guid AppointmentId { get; init; }
    /// <summary>Code court du rendez-vous.</summary>
    public string Code { get; init; } = string.Empty;
    /// <summary>Patient concerné (la personne à charge pour un proche).</summary>
    public Guid PatientId { get; init; }
    /// <summary>Patient qui a réservé : destinataire des messages (RG-039).</summary>
    public Guid BookedByPatientId { get; init; }
    /// <summary>Montant de ce remboursement (francs CFA).</summary>
    public int AmountXof { get; init; }
    /// <summary>Origine fermée : <c>cancellation</c>, <c>unapplied_payment</c> ou <c>manual</c>.</summary>
    public string Cause { get; init; } = string.Empty;
}
