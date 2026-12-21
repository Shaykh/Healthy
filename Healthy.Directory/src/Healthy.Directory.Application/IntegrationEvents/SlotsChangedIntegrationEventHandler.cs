using Healthy.Directory.Application.Abstractions;
using Healthy.Directory.Domain;
using Healthy.Directory.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.IntegrationEvents.Appointment;
using Microsoft.Extensions.Logging;

namespace Healthy.Directory.Application.IntegrationEvents;

/// <summary>
/// Projette <c>appointment.slots-changed</c> (D1) : la prochaine disponibilité d'un praticien sur un site (colonne <c>next_available_at</c>), nulle quand plus rien n'est
/// ouvert, puis recalcule les lignes de recherche du praticien. Livré à l'itération 14 ; le producteur arrive à l'itération 15. Un événement plus ancien est ignoré.
/// </summary>
public sealed class SlotsChangedIntegrationEventHandler(
    ISearchProjectionRepository projections,
    IUnitOfWork unitOfWork,
    ISearchProjector projector,
    ILogger<SlotsChangedIntegrationEventHandler> logger) : IIntegrationEventHandler<SlotsChangedIntegrationEvent>
{
    public async Task HandleAsync(SlotsChangedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        var availability = await projections.GetAvailabilityAsync(integrationEvent.ProfessionalId, integrationEvent.SiteId, cancellationToken);
        if (availability is null)
        {
            await projections.AddAvailabilityAsync(
                PractitionerAvailability.Create(integrationEvent.ProfessionalId, integrationEvent.SiteId, integrationEvent.NextAvailableAt, integrationEvent.OccurredOn), cancellationToken);
        }
        else if (!availability.Apply(integrationEvent.NextAvailableAt, integrationEvent.OccurredOn))
        {
            logger.LogInformation("Availability event of professional {ProfessionalId} is older than the current state; ignored.", integrationEvent.ProfessionalId);
            return;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await projector.RebuildProfessionalAsync(integrationEvent.ProfessionalId, cancellationToken);
    }
}
