using Healthy.Compliance.Domain.Events;
using Healthy.Shared.Domain.Common;

namespace Healthy.Compliance.Domain.Entities;

/// <summary>
/// Version du catalogue de couverture CMU (D9, RG-029) : prestations couvertes et établissements conventionnés. Une version est <b>immuable</b> et conservée ;
/// celle en vigueur est la plus récemment importée (le remplacement est un simple ajout, donc atomique). Information déclarative, sans convention avec la CNAM.
/// </summary>
public sealed class CoverageCatalogVersion : AggregateRoot
{
    /// <summary>Longueur maximale de la source.</summary>
    public const int MaxSourceLength = 200;

    private CoverageCatalogVersion()
    {
    }

    /// <summary>Origine du fichier importé.</summary>
    public string Source { get; private set; } = string.Empty;

    /// <summary>Date de référence du catalogue.</summary>
    public DateOnly ReferenceDate { get; private set; }

    /// <summary>Date (UTC) de l'import, affichée au patient comme date de mise à jour.</summary>
    public DateTime ImportedAt { get; private set; }

    /// <summary>Identifiant de l'administrateur qui a importé (jamais un nom ni un e-mail).</summary>
    public string ImportedBy { get; private set; } = string.Empty;

    /// <summary>Prestations couvertes.</summary>
    public List<CoveredService> CoveredServices { get; private set; } = [];

    /// <summary>Établissements conventionnés.</summary>
    public Guid[] ConventionedEstablishmentIds { get; private set; } = [];

    /// <summary>Valide et crée une version, et lève <see cref="CoverageCatalogImportedEvent"/>.</summary>
    /// <param name="source">Origine du fichier (non vide, 200 caractères au plus).</param>
    /// <param name="referenceDate">Date de référence, renseignée et non future.</param>
    /// <param name="coveredServices">Prestations (au moins une, codes uniques, part de 0 à 1).</param>
    /// <param name="conventionedEstablishmentIds">Établissements conventionnés (identifiants non vides et uniques).</param>
    /// <param name="importedBy">Identifiant de l'administrateur.</param>
    /// <param name="now">Date (UTC) de l'import.</param>
    public static Result<CoverageCatalogVersion> Import(
        string source, DateOnly referenceDate, IEnumerable<CoveredService> coveredServices, IEnumerable<Guid> conventionedEstablishmentIds, string importedBy, DateTime now)
    {
        var services = coveredServices.ToList();
        var establishments = conventionedEstablishmentIds.ToArray();

        if (string.IsNullOrWhiteSpace(source) || source.Length > MaxSourceLength)
            return Invalid("the source must be 1 to 200 characters");
        if (referenceDate == default || referenceDate > DateOnly.FromDateTime(now))
            return Invalid("the reference date is required and must not be in the future");
        if (services.Count == 0)
            return Invalid("at least one covered service is required");
        if (services.Any(s => string.IsNullOrWhiteSpace(s.Code) || string.IsNullOrWhiteSpace(s.Label)))
            return Invalid("each service needs a code and a label");
        if (services.Select(s => s.Code).Distinct(StringComparer.Ordinal).Count() != services.Count)
            return Invalid("service codes must be unique");
        if (services.Any(s => s.PatientShareRate is < 0m or > 1m))
            return Invalid("the patient share must be between 0 and 1");
        if (establishments.Any(id => id == Guid.Empty) || establishments.Distinct().Count() != establishments.Length)
            return Invalid("establishment identifiers must be valid and unique");

        var version = new CoverageCatalogVersion
        {
            Source = source.Trim(),
            ReferenceDate = referenceDate,
            ImportedAt = now,
            ImportedBy = importedBy,
            CoveredServices = services,
            ConventionedEstablishmentIds = establishments
        };
        version.RaiseDomainEvent(new CoverageCatalogImportedEvent(version.Id, referenceDate, now, establishments));
        return Result.Success(version);
    }

    private static Result<CoverageCatalogVersion> Invalid(string reason) =>
        Result.Failure<CoverageCatalogVersion>(ComplianceErrors.InvalidCoverageCatalog(reason));
}
