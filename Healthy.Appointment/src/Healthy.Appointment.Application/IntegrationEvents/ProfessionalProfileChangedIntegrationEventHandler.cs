using Healthy.Appointment.Domain.Agenda;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.IntegrationEvents.Staff;
using Microsoft.Extensions.Logging;

namespace Healthy.Appointment.Application.IntegrationEvents;

/// <summary>
/// Projette <c>staff.professional-profile-changed</c> : nom affiché dans <c>professional_states</c> (table transverse). L'événement porte l'état complet de la fiche : le rejeu
/// et le désordre sont sans effet de bord (un événement plus ancien est ignoré).
/// </summary>
public sealed class ProfessionalProfileChangedIntegrationEventHandler(
    IAgendaRepository repository,
    IUnitOfWork unitOfWork,
    ILogger<ProfessionalProfileChangedIntegrationEventHandler> logger) : IIntegrationEventHandler<ProfessionalProfileChangedIntegrationEvent>
{
    public async Task HandleAsync(ProfessionalProfileChangedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        var state = await repository.GetProfessionalStateAsync(integrationEvent.ProfessionalId, cancellationToken);
        if (state is null)
        {
            state = ProfessionalState.Create(integrationEvent.ProfessionalId);
            state.ApplyProfile(integrationEvent.DisplayName, integrationEvent.OccurredOn);
            await repository.AddProfessionalStateAsync(state, cancellationToken);
        }
        else if (!state.ApplyProfile(integrationEvent.DisplayName, integrationEvent.OccurredOn))
        {
            logger.LogInformation("Professional {ProfessionalId} profile event is older than the current state; ignored.", integrationEvent.ProfessionalId);
            return;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
