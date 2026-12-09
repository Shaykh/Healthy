namespace Healthy.Shared.IntegrationEvents.Staff;

/// <summary>
/// Publié (<c>staff.professional-registered</c>) à la création du profil professionnel (D6, D8). Consommé par Staff (synchronisation Keycloak : <c>professional_id</c>,
/// file <c>staff.identity-sync</c>) et par Notification (projection <c>professional_contacts</c>). Porte l'adresse e-mail du professionnel : classé <c>personal</c>.
/// </summary>
[EventClassification(DataClassification.Personal)]
public sealed record ProfessionalRegisteredIntegrationEvent : IntegrationEvent
{
    /// <summary>Identifiant du professionnel.</summary>
    public Guid ProfessionalId { get; init; }
    /// <summary>Adresse e-mail du professionnel (jamais journalisée en clair).</summary>
    public string Email { get; init; } = string.Empty;
    /// <summary>Prénom.</summary>
    public string FirstName { get; init; } = string.Empty;
    /// <summary>Nom.</summary>
    public string LastName { get; init; } = string.Empty;
}
