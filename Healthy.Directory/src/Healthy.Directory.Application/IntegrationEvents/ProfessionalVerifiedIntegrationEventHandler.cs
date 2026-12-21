using Healthy.Directory.Application.Abstractions;
using Healthy.Directory.Application.Common;
using Healthy.Directory.Domain;
using Healthy.Directory.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.IntegrationEvents.Staff;
using Microsoft.Extensions.Logging;

namespace Healthy.Directory.Application.IntegrationEvents;

/// <summary>
/// Projette <c>staff.professional-verified</c> (vérification, ou levée d'une suspension, D10) puis recalcule la publication de chaque établissement dont le
/// professionnel est membre actif (RG-013).
/// </summary>
public sealed class ProfessionalVerifiedIntegrationEventHandler(
    IProfessionalStateRepository states,
    IPractitionerEstablishmentLookup lookup,
    IEstablishmentContextAccessor contextAccessor,
    IEstablishmentRepository repository,
    IUnitOfWork unitOfWork,
    ISearchProjector projector,
    ILogger<ProfessionalVerifiedIntegrationEventHandler> logger) : IIntegrationEventHandler<ProfessionalVerifiedIntegrationEvent>
{
    public async Task HandleAsync(ProfessionalVerifiedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        var state = await states.GetAsync(integrationEvent.ProfessionalId, cancellationToken);
        if (state is null)
            await states.AddAsync(ProfessionalState.Create(integrationEvent.ProfessionalId, ProfessionalState.VerifiedStatus, integrationEvent.OccurredOn), cancellationToken);
        else if (!state.Apply(ProfessionalState.VerifiedStatus, integrationEvent.OccurredOn))
        {
            logger.LogInformation("Professional {ProfessionalId} verification event is older than the current state; ignored.", integrationEvent.ProfessionalId);
            return;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        foreach (var establishmentId in await lookup.GetEstablishmentIdsAsync(integrationEvent.ProfessionalId, cancellationToken))
        {
            using (contextAccessor.Use(establishmentId))
                await PublicationRefresh.RunAsync(repository, unitOfWork, projector, establishmentId, cancellationToken);
        }
    }
}
