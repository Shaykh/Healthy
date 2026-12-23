namespace Healthy.Shared.IntegrationEvents.Directory;

/// <summary>
/// Publié (<c>directory.site-changed</c>) à chaque création, modification ou désactivation d'un site d'établissement, et une fois par site existant par la commande
/// de rattrapage <c>publish-sites</c> (itération 15, D4). Porte l'état complet du site (pas un delta) : le rejeu et le désordre sont sans effet de bord.
/// Consommé par Appointment (projection <c>sites</c> : validation du site d'une plage). L'établissement est celui de l'enveloppe. Aucune adresse ni coordonnée.
/// </summary>
[EventClassification(DataClassification.Internal)]
public sealed record SiteChangedIntegrationEvent : IntegrationEvent
{
    /// <summary>Identifiant du site.</summary>
    public Guid SiteId { get; init; }

    /// <summary>Nom du site.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Indique si le site est actif (faux après désactivation).</summary>
    public bool Active { get; init; } = true;
}
