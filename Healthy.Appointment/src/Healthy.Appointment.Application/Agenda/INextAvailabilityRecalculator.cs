namespace Healthy.Appointment.Application.Agenda;

/// <summary>
/// Recalcule la prochaine disponibilité réservable en ligne d'un praticien par site (D8) et publie <c>appointment.slots-changed</c> par l'outbox <b>seulement si la valeur change</b>
/// par rapport à la dernière publiée (<c>next_availabilities</c>). Chaque méthode enregistre elle-même (valeur publiée et événement dans la même transaction).
/// </summary>
public interface INextAvailabilityRecalculator
{
    /// <summary>
    /// Recalcule pour le praticien dans l'établissement actif. Les erreurs se propagent : appelé par les consommateurs d'événements (rejeu par le courtier) et par la tâche horaire.
    /// </summary>
    Task RecomputeAsync(Guid professionalId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Comme <see cref="RecomputeAsync"/>, mais une erreur est journalisée et avalée : à utiliser après une écriture déjà enregistrée (plage, blocage), qui ne doit pas échouer parce que
    /// le recalcul échoue ; la tâche horaire corrige la valeur au passage suivant.
    /// </summary>
    Task TryRecomputeAsync(Guid professionalId, CancellationToken cancellationToken = default);

    /// <summary>Recalcule pour tous les praticiens de l'établissement actif qui ont une plage ou une valeur publiée (paramètres ou site modifiés).</summary>
    Task RecomputeEstablishmentAsync(CancellationToken cancellationToken = default);

    /// <summary>Recalcule pour le praticien dans chacun de ses établissements (suspension, qui n'a pas d'établissement).</summary>
    Task RecomputeEverywhereAsync(Guid professionalId, CancellationToken cancellationToken = default);
}
