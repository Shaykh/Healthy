namespace Healthy.Shared.IntegrationEvents.Directory;

/// <summary>
/// Publié (<c>directory.listing-changed</c>) à chaque recalcul de la projection <c>search_entries</c> qui change le nom affiché ou la publication d'une cible
/// (itération 14, D8). Consommé par Patient (projection <c>directory_listings</c>, favoris, RG-028). Aucune adresse, aucun téléphone : classé <c>public</c>.
/// </summary>
[EventClassification(DataClassification.Public)]
public sealed record DirectoryListingChangedIntegrationEvent : IntegrationEvent
{
    /// <summary>Type de la cible : <c>professional</c> ou <c>establishment</c>.</summary>
    public string Kind { get; init; } = string.Empty;
    /// <summary>Identifiant du professionnel ou de l'établissement.</summary>
    public Guid TargetId { get; init; }
    /// <summary>Nom affiché de la fiche.</summary>
    public string DisplayName { get; init; } = string.Empty;
    /// <summary>La fiche est visible dans l'annuaire (RG-020).</summary>
    public bool Published { get; init; }
}
