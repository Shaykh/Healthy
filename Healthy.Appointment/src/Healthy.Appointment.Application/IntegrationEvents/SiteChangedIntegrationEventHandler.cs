using Healthy.Appointment.Application.Agenda;
using Healthy.Appointment.Domain.Agenda;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.IntegrationEvents.Directory;
using Microsoft.Extensions.Logging;

namespace Healthy.Appointment.Application.IntegrationEvents;

/// <summary>
/// Projette <c>directory.site-changed</c> dans <c>sites</c> (D4) : nom et état actif du site, pour valider le site d'une plage. Idempotent : l'identifiant du site est la clé,
/// un événement plus ancien que l'état courant est ignoré.
/// </summary>
public sealed class SiteChangedIntegrationEventHandler(
    IEstablishmentContextAccessor contextAccessor,
    IAgendaRepository repository,
    IUnitOfWork unitOfWork,
    INextAvailabilityRecalculator recalculator,
    ILogger<SiteChangedIntegrationEventHandler> logger) : IIntegrationEventHandler<SiteChangedIntegrationEvent>
{
    public async Task HandleAsync(SiteChangedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        if (integrationEvent.EstablishmentId is not { } establishmentId)
            throw new PermanentIntegrationEventException("directory.site-changed carries no establishment.");

        using (contextAccessor.Use(establishmentId))
        {
            var existing = await repository.GetSiteAsync(integrationEvent.SiteId, cancellationToken);
            if (existing is null)
                await repository.AddSiteAsync(AgendaSite.Create(integrationEvent.SiteId, establishmentId, integrationEvent.Name, integrationEvent.Active, integrationEvent.OccurredOn), cancellationToken);
            else if (!existing.Apply(integrationEvent.Name, integrationEvent.Active, integrationEvent.OccurredOn))
            {
                logger.LogInformation("Site {SiteId} event is older than the current state; ignored.", integrationEvent.SiteId);
                return;
            }

            await unitOfWork.SaveChangesAsync(cancellationToken);
            await recalculator.RecomputeEstablishmentAsync(cancellationToken);
        }
    }
}
