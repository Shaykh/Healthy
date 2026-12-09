namespace Healthy.Shared.IntegrationEvents.Staff;

/// <summary>
/// Publié (<c>staff.professional-submitted</c>) à la soumission d'un profil à la vérification. Consommé par Notification (alerte à l'équipe de vérification).
/// </summary>
[EventClassification(DataClassification.Internal)]
public sealed record ProfessionalSubmittedIntegrationEvent : IntegrationEvent
{
    /// <summary>Identifiant du professionnel.</summary>
    public Guid ProfessionalId { get; init; }
    /// <summary>Date (UTC) de la soumission.</summary>
    public DateTime SubmittedAt { get; init; }
}
