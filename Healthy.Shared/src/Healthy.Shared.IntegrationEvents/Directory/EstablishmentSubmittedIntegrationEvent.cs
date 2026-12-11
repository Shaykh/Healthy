namespace Healthy.Shared.IntegrationEvents.Directory;

/// <summary>
/// Publié (<c>directory.establishment-submitted</c>) à la soumission d'un établissement à la vérification. Consommé par Notification (alerte à l'équipe
/// de vérification, D8). L'établissement est celui de l'enveloppe.
/// </summary>
[EventClassification(DataClassification.Internal)]
public sealed record EstablishmentSubmittedIntegrationEvent : IntegrationEvent
{
    /// <summary>Date (UTC) de la soumission.</summary>
    public DateTime SubmittedAt { get; init; }
}
