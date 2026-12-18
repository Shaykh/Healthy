using Healthy.Directory.Application.Abstractions;
using Healthy.Directory.Domain;
using Healthy.Directory.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.IntegrationEvents.Staff;
using Microsoft.Extensions.Logging;

namespace Healthy.Directory.Application.IntegrationEvents;

/// <summary>
/// Projette <c>staff.act-changed</c> (D4) dans <c>PublicActs</c> (libellé, durée, tarif, acompte, CMU, réservation en ligne) puis recalcule les lignes de recherche de
/// l'établissement de l'événement (tarif « à partir de », présence d'au moins un acte, RG-020). Un acte supprimé est conservé comme pierre tombale ; un événement plus
/// ancien que l'état courant est ignoré.
/// </summary>
public sealed class ActChangedIntegrationEventHandler(
    ISearchProjectionRepository projections,
    IUnitOfWork unitOfWork,
    ISearchProjector projector,
    ILogger<ActChangedIntegrationEventHandler> logger) : IIntegrationEventHandler<ActChangedIntegrationEvent>
{
    public async Task HandleAsync(ActChangedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        if (integrationEvent.EstablishmentId is not { } establishmentId)
            throw new PermanentIntegrationEventException("staff.act-changed carries no establishment.");

        var act = await projections.GetActAsync(integrationEvent.ActId, cancellationToken);
        if (act is null)
        {
            await projections.AddActAsync(
                PublicAct.Create(
                    integrationEvent.ActId, integrationEvent.ProfessionalId, establishmentId, integrationEvent.Label, integrationEvent.DurationMinutes, integrationEvent.FeeXof,
                    integrationEvent.DepositXof, integrationEvent.CmuCovered, integrationEvent.OnlineBooking, integrationEvent.Deleted, integrationEvent.OccurredOn),
                cancellationToken);
        }
        else if (!act.Apply(
            integrationEvent.ProfessionalId, integrationEvent.Label, integrationEvent.DurationMinutes, integrationEvent.FeeXof, integrationEvent.DepositXof, integrationEvent.CmuCovered,
            integrationEvent.OnlineBooking, integrationEvent.Deleted, integrationEvent.OccurredOn))
        {
            logger.LogInformation("Act {ActId} event is older than the current state; ignored.", integrationEvent.ActId);
            return;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await projector.RebuildEstablishmentAsync(establishmentId, cancellationToken);
    }
}
