using Healthy.Shared.Application.Common;
using Healthy.Shared.IntegrationEvents.Staff;
using Healthy.Staff.Application.Identity;

namespace Healthy.Staff.Application.IntegrationEvents;

/// <summary>
/// Consomme <c>staff.professional-registered</c> (publié par Staff lui-même, file <c>staff.identity-sync.professional-registered</c>) : pose <c>professional_id</c>
/// dans Keycloak à la création du profil (D7), puis recalcule le reste de l'identité.
/// </summary>
public sealed class ProfessionalRegisteredIdentitySyncHandler(ProfessionalIdentitySynchronizer synchronizer) : IIntegrationEventHandler<ProfessionalRegisteredIntegrationEvent>
{
    public async Task HandleAsync(ProfessionalRegisteredIntegrationEvent integrationEvent, CancellationToken cancellationToken = default) =>
        await synchronizer.SynchroniseAsync(integrationEvent.ProfessionalId, cancellationToken);
}
