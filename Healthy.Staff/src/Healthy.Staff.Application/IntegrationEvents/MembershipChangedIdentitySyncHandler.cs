using Healthy.Shared.Application.Common;
using Healthy.Shared.IntegrationEvents.Staff;
using Healthy.Staff.Application.Identity;

namespace Healthy.Staff.Application.IntegrationEvents;

/// <summary>
/// Consomme <c>staff.membership-changed</c> (publié par Staff lui-même, file <c>staff.identity-sync.membership-changed</c>) pour recalculer les claims Keycloak du professionnel (D7).
/// Une invitation pas encore acceptée (pas de <c>ProfessionalId</c>) n'a rien à synchroniser.
/// </summary>
public sealed class MembershipChangedIdentitySyncHandler(ProfessionalIdentitySynchronizer synchronizer) : IIntegrationEventHandler<MembershipChangedIntegrationEvent>
{
    public async Task HandleAsync(MembershipChangedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        if (integrationEvent.ProfessionalId is not { } professionalId || professionalId == Guid.Empty)
            return;

        await synchronizer.SynchroniseAsync(professionalId, cancellationToken);
    }
}
