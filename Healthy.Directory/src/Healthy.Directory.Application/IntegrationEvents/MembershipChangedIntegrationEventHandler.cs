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
/// Projette <c>staff.membership-changed</c> dans <c>establishment_practitioners</c> (D10) puis recalcule la publication de l'établissement (RG-013).
/// Le contexte d'établissement de l'événement est positionné avant tout accès (DAT § 3). Idempotent : l'identifiant de l'appartenance est la clé, et un événement
/// plus ancien que l'état courant est ignoré.
/// </summary>
public sealed class MembershipChangedIntegrationEventHandler(
    IEstablishmentContextAccessor contextAccessor,
    IEstablishmentRepository repository,
    IUnitOfWork unitOfWork,
    ISearchProjector projector,
    ILogger<MembershipChangedIntegrationEventHandler> logger) : IIntegrationEventHandler<MembershipChangedIntegrationEvent>
{
    public async Task HandleAsync(MembershipChangedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        if (integrationEvent.EstablishmentId is not { } establishmentId)
            throw new PermanentIntegrationEventException("staff.membership-changed carries no establishment.");

        using (contextAccessor.Use(establishmentId))
        {
            var existing = await repository.GetPractitionerAsync(integrationEvent.MembershipId, cancellationToken);
            if (existing is null)
            {
                await repository.AddPractitionerAsync(
                    EstablishmentPractitioner.Create(
                        integrationEvent.MembershipId, establishmentId, integrationEvent.ProfessionalId, integrationEvent.Roles, integrationEvent.Status, integrationEvent.OccurredOn),
                    cancellationToken);
            }
            else if (!existing.Apply(integrationEvent.ProfessionalId, integrationEvent.Roles, integrationEvent.Status, integrationEvent.OccurredOn))
            {
                logger.LogInformation("Membership {MembershipId} event is older than the current state; ignored.", integrationEvent.MembershipId);
                return;
            }

            await unitOfWork.SaveChangesAsync(cancellationToken);
            if (await PublicationRefresh.RunAsync(repository, unitOfWork, projector, establishmentId, cancellationToken))
                logger.LogInformation("Publication status of establishment {EstablishmentId} changed after membership {MembershipId}.", establishmentId, integrationEvent.MembershipId);
        }
    }
}
