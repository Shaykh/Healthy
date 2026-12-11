using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.IntegrationEvents.Directory;
using Healthy.Staff.Application.Common;
using Healthy.Staff.Domain;
using Healthy.Staff.Domain.Repositories;
using Microsoft.Extensions.Logging;

namespace Healthy.Staff.Application.IntegrationEvents;

/// <summary>
/// Consomme <c>directory.establishment-created</c> : le créateur devient <c>establishment_admin</c> de l'établissement (RG-016, D9) ; il reçoit aussi <c>practitioner</c>
/// pour un cabinet quand il est vérifié, ou la promesse de ce rôle (octroyé à sa vérification) quand il ne l'est pas. Idempotent : un créateur déjà membre n'est pas retraité.
/// Un professionnel sans profil reçoit un profil minimal (sans événement d'inscription) dont l'adresse est complétée au premier enregistrement du profil.
/// </summary>
public sealed class EstablishmentCreatedIntegrationEventHandler(
    IEstablishmentContextAccessor contextAccessor,
    IProfessionalRepository professionals,
    IMembershipRepository memberships,
    IOutboxWriter outboxWriter,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    ILogger<EstablishmentCreatedIntegrationEventHandler> logger) : IIntegrationEventHandler<EstablishmentCreatedIntegrationEvent>
{
    public async Task HandleAsync(EstablishmentCreatedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        if (integrationEvent.EstablishmentId is not { } establishmentId || establishmentId == Guid.Empty)
            throw new PermanentIntegrationEventException("The establishment-created event carries no establishment in its envelope.");
        if (string.IsNullOrWhiteSpace(integrationEvent.CreatedByKeycloakUserId))
            throw new PermanentIntegrationEventException("The establishment-created event carries no creator.");

        var now = timeProvider.GetUtcNow().UtcDateTime;
        using (contextAccessor.Use(establishmentId))
        {
            var professional = await professionals.GetByKeycloakUserIdAsync(integrationEvent.CreatedByKeycloakUserId, cancellationToken);
            if (professional is null)
            {
                professional = Professional.CreateShell(integrationEvent.CreatedByKeycloakUserId, null);
                await professionals.AddAsync(professional, cancellationToken);
            }
            else if (await memberships.FindOpenByProfessionalAsync(professional.Id, cancellationToken) is { } existing && existing.EstablishmentId == establishmentId)
            {
                logger.LogInformation("Creator of establishment {EstablishmentId} is already a member; event ignored.", establishmentId);
                return;
            }

            var isPractice = string.Equals(integrationEvent.Kind, "practice", StringComparison.Ordinal);
            var roles = new List<string> { EstablishmentRoles.EstablishmentAdmin };
            if (isPractice && professional.IsVerified)
                roles.Add(EstablishmentRoles.Practitioner);

            var membership = Membership.CreateActive(establishmentId, professional.Id, professional.Email, roles, isPractice && !professional.IsVerified, now);
            await memberships.AddAsync(membership, cancellationToken);
            await memberships.SyncLinkAsync(membership, cancellationToken);
            await outboxWriter.EnqueueAsync(MembershipEvents.RoutingKey, MembershipEvents.Changed(membership, now), cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
    }
}
