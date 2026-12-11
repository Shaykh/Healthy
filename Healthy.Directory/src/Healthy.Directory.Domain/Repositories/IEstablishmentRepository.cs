namespace Healthy.Directory.Domain.Repositories;

/// <summary>
/// Accès aux données d'un établissement et de ses projections. Toutes les lectures et écritures s'exécutent au titre du contexte d'établissement
/// actif (RLS et filtre EF) : l'appelant positionne ce contexte, qui est lu à chaque ouverture de connexion (D3).
/// </summary>
public interface IEstablishmentRepository
{
    /// <summary>Établissement du contexte actif, ou <see langword="null"/> s'il n'est pas visible.</summary>
    Task<Establishment?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Ajoute un établissement.</summary>
    Task AddAsync(Establishment establishment, CancellationToken cancellationToken = default);

    /// <summary>Sites de l'établissement, par nom.</summary>
    Task<IReadOnlyList<Site>> GetSitesAsync(Guid establishmentId, CancellationToken cancellationToken = default);

    /// <summary>Ajoute un site (et sa position géographique si elle est connue).</summary>
    Task AddSiteAsync(Site site, CancellationToken cancellationToken = default);

    /// <summary>Version en vigueur des paramètres (la plus récente), ou <see langword="null"/>.</summary>
    Task<EstablishmentSettings?> GetCurrentSettingsAsync(Guid establishmentId, CancellationToken cancellationToken = default);

    /// <summary>Ajoute une version des paramètres.</summary>
    Task AddSettingsAsync(EstablishmentSettings settings, CancellationToken cancellationToken = default);

    /// <summary>Justificatifs connus de l'établissement.</summary>
    Task<IReadOnlyList<EstablishmentDocument>> GetDocumentsAsync(Guid establishmentId, CancellationToken cancellationToken = default);

    /// <summary>Ajoute un justificatif s'il n'est pas déjà connu ; renvoie <see langword="false"/> pour un doublon.</summary>
    Task<bool> AddDocumentIfAbsentAsync(EstablishmentDocument document, CancellationToken cancellationToken = default);

    /// <summary>Appartenance projetée, ou <see langword="null"/>.</summary>
    Task<EstablishmentPractitioner?> GetPractitionerAsync(Guid membershipId, CancellationToken cancellationToken = default);

    /// <summary>Ajoute une appartenance projetée.</summary>
    Task AddPractitionerAsync(EstablishmentPractitioner practitioner, CancellationToken cancellationToken = default);

    /// <summary>Nombre de praticiens vérifiés (professionnel <see cref="ProfessionalState.IsVerified"/>) membres actifs de l'établissement (RG-013).</summary>
    Task<int> CountVerifiedActivePractitionersAsync(Guid establishmentId, CancellationToken cancellationToken = default);
}
