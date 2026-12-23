using Healthy.Appointment.Domain.Repositories;
using Microsoft.Extensions.Logging;

namespace Healthy.Appointment.Application.Agenda;

/// <summary>
/// Recalcul périodique d'un praticien de l'établissement actif (tâche horaire, D8) : exécute <see cref="INextAvailabilityRecalculator.RecomputeAsync"/> sous le verrou de
/// <see cref="INextAvailabilityGate"/> (<c>FOR UPDATE SKIP LOCKED</c>). À appeler sous le contexte de l'établissement, dans une portée de services créée après la pose du contexte.
/// </summary>
public sealed class NextAvailabilityRefresher(IAgendaRepository repository, INextAvailabilityGate gate, INextAvailabilityRecalculator recalculator, ILogger<NextAvailabilityRefresher> logger)
{
    /// <summary>Praticiens de l'établissement actif qui ont une valeur publiée non nulle : la tâche horaire les ajoute aux couples qui ont des plages (REV-15-003).</summary>
    public Task<IReadOnlyList<Guid>> ListPublishedAsync(CancellationToken cancellationToken) => repository.ListProfessionalsWithPublishedValueAsync(cancellationToken);

    /// <summary>Recalcule le praticien ; renvoie <see langword="false"/> si une autre instance le traite déjà.</summary>
    public async Task<bool> RefreshAsync(Guid professionalId, CancellationToken cancellationToken)
    {
        var processed = await gate.TryRunAsync(professionalId, token => recalculator.RecomputeAsync(professionalId, token), cancellationToken);
        if (!processed)
            logger.LogDebug("Next availability of professional {ProfessionalId} is being refreshed by another instance; skipped.", professionalId);

        return processed;
    }
}
