using Healthy.Directory.Domain;

namespace Healthy.Directory.Application.Abstractions;

/// <summary>Critères normalisés d'une recherche (déjà validés par le handler ; le texte est sans accents, RG-023).</summary>
/// <param name="Text">Texte normalisé (<see cref="TextNormalizer"/>), ou <see langword="null"/>.</param>
/// <param name="Specialty">Code de spécialité.</param>
/// <param name="Commune">Code de commune.</param>
/// <param name="Neighbourhood">Code de quartier.</param>
/// <param name="Latitude">Latitude de la position, avec <paramref name="Longitude"/>.</param>
/// <param name="Longitude">Longitude de la position.</param>
/// <param name="RadiusMeters">Rayon en mètres, appliqué seulement avec une position.</param>
/// <param name="AvailableBefore">Prochaine disponibilité antérieure à cette date.</param>
/// <param name="MaxFeeXof">Tarif « à partir de » maximal.</param>
/// <param name="AcceptsCmu">Établissement conventionné seulement.</param>
/// <param name="Mode">Mode de consultation.</param>
/// <param name="Gender">Genre du praticien (sans effet sur les établissements).</param>
/// <param name="Sort"><c>availability</c>, <c>distance</c> ou <c>fee</c>.</param>
/// <param name="Skip">Entrées à ignorer.</param>
/// <param name="Take">Taille de page.</param>
public sealed record DirectorySearchCriteria(
    string? Text, string? Specialty, string? Commune, string? Neighbourhood, double? Latitude, double? Longitude, double? RadiusMeters,
    DateTime? AvailableBefore, int? MaxFeeXof, bool AcceptsCmu, string? Mode, string? Gender, string Sort, int Skip, int Take);

/// <summary>Ligne de résultat : le site retenu pour un praticien ou un établissement (le plus proche pour les tris par distance et par tarif avec une position, sinon celui de la prochaine disponibilité la plus proche).</summary>
public sealed record DirectorySearchRow(
    string Kind, Guid TargetId, Guid SiteId, string DisplayName, string[] SpecialtyCodes, string CommuneCode, string? NeighbourhoodCode, string? Landmark,
    double? DistanceMeters, int? FeeMinXof, bool AcceptsCmu, string[] Modes, bool Verified, DateTime? NextAvailableAt,
    double? Latitude, double? Longitude);

/// <summary>Page de lignes et nombre total d'entrées (après regroupement par praticien).</summary>
public sealed record DirectorySearchPage(IReadOnlyList<DirectorySearchRow> Rows, int TotalCount);

/// <summary>Données d'une fiche praticien : profil, lignes de recherche (un lieu par site publié) et actes des établissements publiés.</summary>
public sealed record ProfessionalPublicData(PractitionerProfile Profile, IReadOnlyList<SearchEntry> Entries, IReadOnlyList<PublicAct> Acts);

/// <summary>Données d'une fiche établissement : lignes de l'établissement (un lieu par site) et lignes de ses praticiens publiés.</summary>
public sealed record EstablishmentPublicData(IReadOnlyList<SearchEntry> Entries, IReadOnlyList<SearchEntry> PractitionerEntries);

/// <summary>
/// Lecture publique de l'annuaire (US-020 à US-024) dans la projection <c>search_entries</c> et les tables publiques (D3, D5, D6). Aucun contexte d'établissement :
/// les tables lues ne sont pas sous RLS.
/// </summary>
public interface IDirectorySearchReader
{
    /// <summary>Recherche : filtres combinables, regroupement par praticien (un site par cible), tri et pagination en une requête.</summary>
    Task<DirectorySearchPage> SearchAsync(DirectorySearchCriteria criteria, CancellationToken cancellationToken = default);

    /// <summary>Fiche d'un praticien publié, ou <see langword="null"/> s'il n'a aucune ligne (non publié).</summary>
    Task<ProfessionalPublicData?> GetProfessionalAsync(Guid professionalId, CancellationToken cancellationToken = default);

    /// <summary>Fiche d'un établissement publié, ou <see langword="null"/> s'il n'a aucune ligne (non publié).</summary>
    Task<EstablishmentPublicData?> GetEstablishmentAsync(Guid establishmentId, CancellationToken cancellationToken = default);
}
