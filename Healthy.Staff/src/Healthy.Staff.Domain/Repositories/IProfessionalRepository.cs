namespace Healthy.Staff.Domain.Repositories;

/// <summary>
/// Accès aux professionnels et à leurs projections locales (justificatifs, référentiels). Tables transverses : aucune isolation par établissement.
/// </summary>
public interface IProfessionalRepository
{
    /// <summary>Professionnel par identifiant, ou <see langword="null"/>.</summary>
    Task<Professional?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Professionnel par identifiant Keycloak (<c>sub</c>), ou <see langword="null"/>.</summary>
    Task<Professional?> GetByKeycloakUserIdAsync(string keycloakUserId, CancellationToken cancellationToken = default);

    /// <summary>Professionnels dont l'adresse (normalisée) est exactement celle donnée.</summary>
    Task<IReadOnlyList<Professional>> FindByEmailAsync(string normalisedEmail, CancellationToken cancellationToken = default);

    /// <summary>
    /// Professionnels dont le prénom, le nom, « prénom nom » ou l'adresse contient le texte (sans tenir compte de la casse), quel que soit leur statut,
    /// triés par nom puis prénom, dans la limite donnée (recherche de l'administrateur de plateforme).
    /// </summary>
    Task<IReadOnlyList<Professional>> SearchAsync(string term, int limit, CancellationToken cancellationToken = default);

    /// <summary>Tous les professionnels, du plus ancien au plus récent (commande d'exploitation <c>republish-directory</c>).</summary>
    Task<IReadOnlyList<Professional>> ListAllAsync(CancellationToken cancellationToken = default);

    /// <summary>Ajoute un professionnel.</summary>
    Task AddAsync(Professional professional, CancellationToken cancellationToken = default);

    /// <summary>Professionnels en attente de vérification, du plus ancien au plus récent, avec le total.</summary>
    Task<(IReadOnlyList<Professional> Items, int TotalCount)> ListPendingAsync(int page, int pageSize, CancellationToken cancellationToken = default);

    /// <summary>Justificatifs connus du professionnel.</summary>
    Task<IReadOnlyList<ProfessionalDocument>> GetDocumentsAsync(Guid professionalId, CancellationToken cancellationToken = default);

    /// <summary>Justificatifs connus de plusieurs professionnels.</summary>
    Task<IReadOnlyList<ProfessionalDocument>> GetDocumentsAsync(IReadOnlyCollection<Guid> professionalIds, CancellationToken cancellationToken = default);

    /// <summary>Ajoute un justificatif s'il n'est pas déjà connu ; renvoie <see langword="false"/> pour un doublon.</summary>
    Task<bool> AddDocumentIfAbsentAsync(ProfessionalDocument document, CancellationToken cancellationToken = default);

    /// <summary>Entrées du référentiel local pour un genre et des codes.</summary>
    Task<IReadOnlyList<ReferentialProjection>> GetReferentialsAsync(string kind, IReadOnlyCollection<string> codes, CancellationToken cancellationToken = default);

    /// <summary>Ajoute une entrée du référentiel local.</summary>
    Task AddReferentialAsync(ReferentialProjection entry, CancellationToken cancellationToken = default);
}
