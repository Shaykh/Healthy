using Healthy.Patient.Domain.Favorites;

namespace Healthy.Patient.Domain.Repositories;

/// <summary>Résultat de <see cref="IFavoriteRepository.AddWithinLimitAsync"/>.</summary>
public enum FavoriteAddOutcome
{
    /// <summary>Favori ajouté.</summary>
    Added,

    /// <summary>La cible est déjà en favori (contrôle sous verrou ou unicité en base).</summary>
    AlreadyExists,

    /// <summary>La limite est atteinte.</summary>
    LimitReached
}

/// <summary>Favori tel que renvoyé au patient : le nom et la disponibilité viennent de la projection <see cref="DirectoryListing"/> (RG-028).</summary>
public sealed record FavoriteView(Guid Id, Guid TargetId, string TargetKind, string DisplayName, bool Available);

/// <summary>
/// Dépôt des favoris (D8) et de la projection <c>directory_listings</c>. Les favoris sont sous RLS par <c>app.patient_id</c> : l'appelant les lit et les écrit sous le contexte du patient.
/// La projection est publique (aucune RLS) et s'écrit sans contexte patient (consommateur d'événement).
/// </summary>
public interface IFavoriteRepository
{
    /// <summary>Nombre de favoris du patient.</summary>
    Task<int> CountAsync(Guid patientId, CancellationToken cancellationToken = default);

    /// <summary>Favori du patient par identifiant, ou <see langword="null"/>.</summary>
    Task<Favorite?> FindAsync(Guid patientId, Guid favoriteId, CancellationToken cancellationToken = default);

    /// <summary>Indique si la cible est déjà en favori du patient.</summary>
    Task<bool> ExistsAsync(Guid patientId, string kind, Guid targetId, CancellationToken cancellationToken = default);

    /// <summary>Ajoute un favori.</summary>
    Task AddAsync(Favorite favorite, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ajoute le favori <b>sous verrou</b> : dans une transaction, verrouille la ligne du patient (<c>SELECT … FOR UPDATE</c>), revérifie le doublon et la limite, puis valide.
    /// Deux ajouts simultanés d'un même patient sont ainsi sérialisés (REV-14-005). L'écriture est validée par cette méthode, non par l'unité de travail.
    /// </summary>
    /// <param name="favorite">Favori à ajouter.</param>
    /// <param name="limit">Nombre maximal de favoris par patient.</param>
    Task<FavoriteAddOutcome> AddWithinLimitAsync(Favorite favorite, int limit, CancellationToken cancellationToken = default);

    /// <summary>Retire un favori.</summary>
    void Remove(Favorite favorite);

    /// <summary>Supprime tous les favoris du patient (anonymisation du compte).</summary>
    Task RemoveAllAsync(Guid patientId, CancellationToken cancellationToken = default);

    /// <summary>Favoris du patient (plus anciens d'abord), avec nom et disponibilité issus de la projection ; une cible absente de la projection est indisponible.</summary>
    Task<IReadOnlyList<FavoriteView>> ListAsync(Guid patientId, CancellationToken cancellationToken = default);

    /// <summary>Ligne de projection d'une cible, ou <see langword="null"/>.</summary>
    Task<DirectoryListing?> FindListingAsync(string kind, Guid targetId, CancellationToken cancellationToken = default);

    /// <summary>Ajoute une ligne de projection.</summary>
    Task AddListingAsync(DirectoryListing listing, CancellationToken cancellationToken = default);
}
