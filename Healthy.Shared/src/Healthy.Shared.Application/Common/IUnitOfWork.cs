namespace Healthy.Shared.Application.Common;

/// <summary>
/// Unité de travail : valide la transaction en cours (par exemple le <c>SaveChanges</c> d'un <c>DbContext</c>).
/// Elle permet d'écrire les événements de domaine dans l'outbox, dans la même transaction que les données métier.
/// </summary>
public interface IUnitOfWork
{
    /// <summary>
    /// Valide les changements en attente dans une seule transaction, y compris les lignes d'outbox écrites par les handlers d'événements de domaine.
    /// </summary>
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
