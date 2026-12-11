using Healthy.Notification.Domain.Entities;
using Healthy.Notification.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.IntegrationEvents.Staff;
using Microsoft.Extensions.Logging;

namespace Healthy.Notification.Application.IntegrationEvents;

/// <summary>
/// Projette <c>staff.membership-changed</c> dans <c>establishment_admins</c> (D8) pour retrouver les administrateurs actifs d'un établissement. Le contexte
/// d'établissement de l'événement est positionné avant tout accès (RLS, DAT § 3). Idempotent : l'identifiant de l'appartenance est la clé, et un événement plus
/// ancien que l'état courant est ignoré.
/// </summary>
public sealed class MembershipChangedIntegrationEventHandler(
    IEstablishmentContextAccessor contextAccessor,
    IEmailProjectionRepository projections,
    IUnitOfWork unitOfWork,
    ILogger<MembershipChangedIntegrationEventHandler> logger) : IIntegrationEventHandler<MembershipChangedIntegrationEvent>
{
    public async Task HandleAsync(MembershipChangedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        if (integrationEvent.EstablishmentId is not { } establishmentId)
            throw new PermanentIntegrationEventException("staff.membership-changed carries no establishment.");

        using (contextAccessor.Use(establishmentId))
        {
            var existing = await projections.GetAdminAsync(integrationEvent.MembershipId, cancellationToken);
            if (existing is null)
            {
                await projections.AddAdminAsync(
                    EstablishmentAdmin.Create(integrationEvent.MembershipId, establishmentId, integrationEvent.ProfessionalId, integrationEvent.Roles, integrationEvent.Status, integrationEvent.OccurredOn),
                    cancellationToken);
            }
            else if (!existing.Apply(integrationEvent.ProfessionalId, integrationEvent.Roles, integrationEvent.Status, integrationEvent.OccurredOn))
            {
                logger.LogInformation("Membership {MembershipId} event is older than the current state; ignored.", integrationEvent.MembershipId);
                return;
            }

            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
    }
}
