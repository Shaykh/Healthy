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
/// Projette <c>staff.professional-verification-withdrawn</c> (D6) puis recalcule la publication de chaque établissement dont le professionnel est membre actif :
/// un établissement qui n'a plus de praticien vérifié revient de <c>published</c> à <c>verified</c> (RG-013).
/// </summary>
public sealed class ProfessionalVerificationWithdrawnIntegrationEventHandler(
    IProfessionalStateRepository states,
    IPractitionerEstablishmentLookup lookup,
    IEstablishmentContextAccessor contextAccessor,
    IEstablishmentRepository repository,
    IUnitOfWork unitOfWork,
    ISearchProjector projector,
    ILogger<ProfessionalVerificationWithdrawnIntegrationEventHandler> logger) : IIntegrationEventHandler<ProfessionalVerificationWithdrawnIntegrationEvent>
{
    public async Task HandleAsync(ProfessionalVerificationWithdrawnIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        var state = await states.GetAsync(integrationEvent.ProfessionalId, cancellationToken);
        if (state is null)
            await states.AddAsync(ProfessionalState.Create(integrationEvent.ProfessionalId, ProfessionalState.WithdrawnStatus, integrationEvent.OccurredOn), cancellationToken);
        else if (!state.Apply(ProfessionalState.WithdrawnStatus, integrationEvent.OccurredOn))
        {
            logger.LogInformation("Professional {ProfessionalId} verification-withdrawn event is older than the current state; ignored.", integrationEvent.ProfessionalId);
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
