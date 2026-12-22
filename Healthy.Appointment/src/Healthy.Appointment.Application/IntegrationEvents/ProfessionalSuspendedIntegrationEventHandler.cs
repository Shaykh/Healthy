using Healthy.Appointment.Application.Agenda;
using Healthy.Appointment.Domain.Agenda;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.IntegrationEvents.Staff;
using Microsoft.Extensions.Logging;

namespace Healthy.Appointment.Application.IntegrationEvents;

/// <summary>
/// Projette <c>staff.professional-suspended</c> (RG-015) dans <c>professional_states</c> (table transverse : l'événement n'a pas d'établissement) : un praticien suspendu ne reçoit plus
/// de plage et ne produit plus de créneau public. Idempotent ; un événement plus ancien que le dernier appliqué est ignoré.
/// </summary>
public sealed class ProfessionalSuspendedIntegrationEventHandler(
    IAgendaRepository repository,
    IUnitOfWork unitOfWork,
    INextAvailabilityRecalculator recalculator,
    ILogger<ProfessionalSuspendedIntegrationEventHandler> logger) : IIntegrationEventHandler<ProfessionalSuspendedIntegrationEvent>
{
    public async Task HandleAsync(ProfessionalSuspendedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        var state = await repository.GetProfessionalStateAsync(integrationEvent.ProfessionalId, cancellationToken);
        if (state is null)
        {
            state = ProfessionalState.Create(integrationEvent.ProfessionalId);
            state.ApplySuspension(integrationEvent.Until, integrationEvent.OccurredOn);
            await repository.AddProfessionalStateAsync(state, cancellationToken);
        }
        else if (!state.ApplySuspension(integrationEvent.Until, integrationEvent.OccurredOn))
        {
            logger.LogInformation("Professional {ProfessionalId} suspension event is older than the current state; ignored.", integrationEvent.ProfessionalId);
            return;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await recalculator.RecomputeEverywhereAsync(integrationEvent.ProfessionalId, cancellationToken);
    }
}
