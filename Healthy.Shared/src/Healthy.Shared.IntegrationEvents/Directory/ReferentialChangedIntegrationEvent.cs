namespace Healthy.Shared.IntegrationEvents.Directory;

/// <summary>
/// Publié (<c>directory.referential-changed</c>) à chaque création, modification, activation ou désactivation d'une entrée de référentiel (D15). Consommé par
/// Staff (projection locale des spécialités et professions). Événement public : aucune donnée personnelle.
/// </summary>
[EventClassification(DataClassification.Public)]
public sealed record ReferentialChangedIntegrationEvent : IntegrationEvent
{
    /// <summary>Genre : <c>specialties</c>, <c>professions</c>, <c>communes</c> ou <c>neighbourhoods</c>.</summary>
    public string Kind { get; init; } = string.Empty;
    /// <summary>Code de l'entrée.</summary>
    public string Code { get; init; } = string.Empty;
    /// <summary>Libellé.</summary>
    public string Label { get; init; } = string.Empty;
    /// <summary>Code parent, ou <see langword="null"/>.</summary>
    public string? ParentCode { get; init; }
    /// <summary>Entrée proposée.</summary>
    public bool Active { get; init; }
    /// <summary>Professions seulement : inscription à un Ordre exigée.</summary>
    public bool? RequiresOrderRegistration { get; init; }
}
