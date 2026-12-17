namespace Healthy.Directory.Application.Abstractions;

/// <summary>
/// Recalcul de la projection de recherche <c>search_entries</c> (D3, DAT § 7), <b>par clé</b> : toutes les lignes d'un établissement (établissement et praticiens qui y
/// exercent) sont recalculées en bloc à partir de l'état courant des projections, puis comparées aux lignes existantes. Idempotent et indifférent à l'ordre des
/// événements. Chaque recalcul publie <c>directory.listing-changed</c> (outbox) pour les cibles dont le nom affiché ou la publication change, et valide ses changements
/// (<see cref="IUnitOfWork"/> de l'appelant non requis).
/// </summary>
public interface ISearchProjector
{
    /// <summary>Recalcule les lignes d'un établissement ; sans effet de fond si l'établissement est inconnu (ses lignes sont retirées).</summary>
    Task RebuildEstablishmentAsync(Guid establishmentId, CancellationToken cancellationToken = default);

    /// <summary>Recalcule les lignes de chaque établissement dont le professionnel est membre actif.</summary>
    Task RebuildProfessionalAsync(Guid professionalId, CancellationToken cancellationToken = default);

    /// <summary>Reconstruction complète : recalcule chaque établissement connu et retire les lignes des établissements disparus (<c>rebuild-search</c>).</summary>
    /// <returns>Nombre d'établissements recalculés.</returns>
    Task<int> RebuildAllAsync(CancellationToken cancellationToken = default);
}
