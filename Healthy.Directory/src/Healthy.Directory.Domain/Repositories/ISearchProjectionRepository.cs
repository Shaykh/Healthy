namespace Healthy.Directory.Domain.Repositories;

/// <summary>
/// Accès aux projections publiques de la recherche (D3, D4) : profils des praticiens, actes publiés, disponibilités, catalogue CMU et lignes de <c>search_entries</c>.
/// Toutes ces tables sont publiques et hors RLS (exception figée par un test d'architecture) ; l'appelant valide ensuite par l'unité de travail.
/// </summary>
public interface ISearchProjectionRepository
{
    /// <summary>Profil d'un praticien, ou <see langword="null"/>.</summary>
    Task<PractitionerProfile?> GetProfileAsync(Guid professionalId, CancellationToken cancellationToken = default);

    /// <summary>Ajoute un profil.</summary>
    Task AddProfileAsync(PractitionerProfile profile, CancellationToken cancellationToken = default);

    /// <summary>Acte projeté, ou <see langword="null"/>.</summary>
    Task<PublicAct?> GetActAsync(Guid actId, CancellationToken cancellationToken = default);

    /// <summary>Ajoute un acte projeté.</summary>
    Task AddActAsync(PublicAct act, CancellationToken cancellationToken = default);

    /// <summary>Disponibilité d'un praticien sur un site, ou <see langword="null"/>.</summary>
    Task<PractitionerAvailability?> GetAvailabilityAsync(Guid professionalId, Guid siteId, CancellationToken cancellationToken = default);

    /// <summary>Ajoute une disponibilité.</summary>
    Task AddAvailabilityAsync(PractitionerAvailability availability, CancellationToken cancellationToken = default);

    /// <summary>Catalogue CMU en vigueur, ou <see langword="null"/> tant qu'aucun n'est importé.</summary>
    Task<CoverageCatalogState?> GetCoverageStateAsync(CancellationToken cancellationToken = default);

    /// <summary>Ajoute l'état du catalogue CMU.</summary>
    Task AddCoverageStateAsync(CoverageCatalogState state, CancellationToken cancellationToken = default);

    /// <summary>Établissements dont au moins une ligne de recherche porte <c>AcceptsCmu</c> vrai : état réellement projeté, par opposition au catalogue enregistré.</summary>
    Task<IReadOnlyCollection<Guid>> GetEstablishmentsAcceptingCmuAsync(CancellationToken cancellationToken = default);
}
