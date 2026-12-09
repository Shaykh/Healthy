namespace Healthy.Shared.IntegrationEvents.Staff;

/// <summary>
/// Publié (<c>staff.membership-changed</c>) à chaque changement d'une appartenance (invitation, acceptation, révocation, expiration, changement de rôles).
/// L'établissement est celui de l'enveloppe (<see cref="IntegrationEvent.EstablishmentId"/>, renseigné par le producteur). Consommé par Directory (projection <c>establishment_practitioners</c>), Staff (synchronisation du claim <c>establishments</c>, D7) et Notification.
/// </summary>
[EventClassification(DataClassification.Internal)]
public sealed record MembershipChangedIntegrationEvent : IntegrationEvent
{
    /// <summary>Identifiant de l'appartenance.</summary>
    public Guid MembershipId { get; init; }
    /// <summary>Identifiant du professionnel ; absent tant que l'invitation n'est pas acceptée.</summary>
    public Guid? ProfessionalId { get; init; }
    /// <summary>Rôles détenus dans l'établissement.</summary>
    public IReadOnlyList<string> Roles { get; init; } = [];
    /// <summary>Statut : <c>invited</c>, <c>active</c>, <c>revoked</c> ou <c>expired</c>.</summary>
    public string Status { get; init; } = string.Empty;
}
