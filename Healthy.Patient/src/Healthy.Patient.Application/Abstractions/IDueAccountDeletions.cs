namespace Healthy.Patient.Application.Abstractions;

/// <summary>
/// Source des suppressions de compte échues (D10) : liste les patients dont la demande est arrivée à échéance, puis exécute le traitement d'un patient dans une transaction
/// qui verrouille sa ligne (<c>FOR UPDATE SKIP LOCKED</c>) : avec plusieurs instances, une seule exécute la suppression d'un patient donné.
/// </summary>
public interface IDueAccountDeletions
{
    /// <summary>Identifiants (au plus <paramref name="batchSize"/>) des patients en <c>deletion_pending</c> dont l'échéance est atteinte à <paramref name="now"/>.</summary>
    Task<IReadOnlyList<Guid>> ListDueAsync(DateTime now, int batchSize, CancellationToken cancellationToken = default);

    /// <summary>
    /// Verrouille la ligne du patient (sans attendre) et, si elle est toujours échue, exécute <paramref name="work"/> dans la même transaction.
    /// Renvoie <see langword="false"/> quand la ligne est verrouillée par une autre instance ou n'est plus échue (le travail n'est pas exécuté).
    /// </summary>
    Task<bool> TryProcessAsync(Guid patientId, DateTime now, Func<CancellationToken, Task> work, CancellationToken cancellationToken = default);
}
