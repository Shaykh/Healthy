using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.IntegrationEvents.Staff;
using Healthy.Staff.Application.Common;
using Healthy.Staff.Domain.Repositories;
using Microsoft.Extensions.Logging;

namespace Healthy.Staff.Application.IntegrationEvents;

/// <summary>
/// Consomme <c>staff.professional-verified</c> (publié par Staff lui-même) pour octroyer <c>practitioner</c> au créateur d'un cabinet dont l'octroi était promis (RG-016, RG-011).
/// Chaque appartenance est traitée sous le contexte de son établissement, dans sa propre transaction, via les liens transverses. Idempotent : sans promesse en attente, rien n'est écrit.
/// </summary>
public sealed class ProfessionalVerifiedIntegrationEventHandler(
    IMembershipRepository memberships,
    IEstablishmentContextAccessor contextAccessor,
    IOutboxWriter outboxWriter,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    ILogger<ProfessionalVerifiedIntegrationEventHandler> logger) : IIntegrationEventHandler<ProfessionalVerifiedIntegrationEvent>
{
    public async Task HandleAsync(ProfessionalVerifiedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        var links = await memberships.GetPendingPractitionerLinksAsync(integrationEvent.ProfessionalId, cancellationToken);
        foreach (var link in links)
        {
            using (contextAccessor.Use(link.LinkedEstablishmentId))
            {
                var membership = await memberships.GetAsync(link.Id, cancellationToken);
                if (membership is null || !membership.GrantPractitionerIfPending())
                    continue;

                await memberships.SyncLinkAsync(membership, cancellationToken);
                await outboxWriter.EnqueueAsync(
                    MembershipEvents.RoutingKey, MembershipEvents.Changed(membership, timeProvider.GetUtcNow().UtcDateTime), cancellationToken);
                await unitOfWork.SaveChangesAsync(cancellationToken);
                logger.LogInformation("Practitioner role granted to professional {ProfessionalId} in establishment {EstablishmentId}.", integrationEvent.ProfessionalId, link.LinkedEstablishmentId);
            }
        }
    }
}
