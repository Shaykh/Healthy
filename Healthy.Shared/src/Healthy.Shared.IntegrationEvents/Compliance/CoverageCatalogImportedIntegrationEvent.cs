namespace Healthy.Shared.IntegrationEvents.Compliance;

/// <summary>
/// Publié (<c>compliance.coverage-catalog-imported</c>) dans la transaction de l'import du catalogue de couverture CMU (itération 14, D9). Consommé par Directory
/// (colonne <c>accepts_cmu</c> de <c>search_entries</c>). Identifiants et dates seulement : classé <c>public</c>.
/// </summary>
[EventClassification(DataClassification.Public)]
public sealed record CoverageCatalogImportedIntegrationEvent : IntegrationEvent
{
    /// <summary>Identifiant de la version importée.</summary>
    public Guid VersionId { get; init; }
    /// <summary>Date de référence du catalogue.</summary>
    public DateOnly ReferenceDate { get; init; }
    /// <summary>Instant de l'import (UTC).</summary>
    public DateTime ImportedAt { get; init; }
    /// <summary>Établissements conventionnés de la version importée.</summary>
    public IReadOnlyList<Guid> ConventionedEstablishmentIds { get; init; } = [];
}
