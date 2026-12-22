namespace Healthy.Appointment.Domain.Repositories;

/// <summary>
/// Porte de la tâche horaire de recalcul des prochaines disponibilités (D8) : exécute le travail d'un praticien de l'établissement actif dans une transaction qui verrouille ses
/// lignes de <c>next_availabilities</c> par <c>FOR UPDATE SKIP LOCKED</c> (même modèle que l'anonymisation des comptes de Patient) : avec plusieurs instances, une seule
/// traite un praticien à la fois.
/// </summary>
public interface INextAvailabilityGate
{
    /// <summary>
    /// Exécute <paramref name="work"/> sous le verrou. Renvoie <see langword="false"/> sans l'exécuter si les lignes du praticien existent mais sont déjà verrouillées par une autre instance ;
    /// sans ligne, le travail s'exécute (la contrainte d'unicité praticien-site protège contre une double création).
    /// </summary>
    Task<bool> TryRunAsync(Guid professionalId, Func<CancellationToken, Task> work, CancellationToken cancellationToken = default);
}
