using Healthy.Compliance.Domain.Entities;

namespace Healthy.Compliance.Application.DTOs;

/// <summary>Prestation couverte telle que le contrat l'expose (<c>CoveredService</c>).</summary>
public sealed record CoveredServiceResponse(string Code, string Label, decimal PatientShareRate);

/// <summary>Catalogue de couverture CMU en vigueur (contrat : <c>CoverageCatalog</c>).</summary>
public sealed record CoverageCatalogResponse
{
    /// <summary>Identifiant de la version (non exposé par le contrat ; sert l'import, la trace et les tests).</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public Guid VersionId { get; init; }
    /// <summary>Prestations couvertes.</summary>
    public IReadOnlyList<CoveredServiceResponse> CoveredServices { get; init; } = [];
    /// <summary>Établissements conventionnés.</summary>
    public IReadOnlyList<Guid> ConventionedEstablishmentIds { get; init; } = [];
    /// <summary>Origine du fichier importé.</summary>
    public string Source { get; init; } = string.Empty;
    /// <summary>Date de référence du catalogue.</summary>
    public DateOnly ReferenceDate { get; init; }
    /// <summary>Date (UTC) d'import de la version en vigueur, affichée au patient (RG-029).</summary>
    public DateTime UpdatedAt { get; init; }

    /// <summary>Projette une version.</summary>
    public static CoverageCatalogResponse From(CoverageCatalogVersion version) => new()
    {
        VersionId = version.Id,
        CoveredServices = version.CoveredServices.Select(s => new CoveredServiceResponse(s.Code, s.Label, s.PatientShareRate)).ToList(),
        ConventionedEstablishmentIds = version.ConventionedEstablishmentIds,
        Source = version.Source,
        ReferenceDate = version.ReferenceDate,
        UpdatedAt = version.ImportedAt
    };
}

/// <summary>Une version importée du catalogue (contrat : <c>CoverageCatalogVersionSummary</c>).</summary>
public sealed record CoverageCatalogVersionSummaryResponse(
    Guid Id, string Source, DateOnly ReferenceDate, DateTime ImportedAt, string ImportedBy, int ServiceCount, int ConventionedEstablishmentCount, bool Current);
