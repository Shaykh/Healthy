using Healthy.Shared.Application.Common;
using Healthy.Shared.IntegrationEvents.Directory;
using Healthy.Staff.Domain;
using Healthy.Staff.Domain.Repositories;
using Microsoft.Extensions.Logging;

namespace Healthy.Staff.Application.IntegrationEvents;

/// <summary>
/// Consomme <c>directory.referential-changed</c> et projette les professions et spécialités (actif, Ordre exigé) : elles valident le profil et la soumission (RG-010, D15).
/// Les autres genres de référentiel sont ignorés ; un événement plus ancien que l'état projeté l'est aussi.
/// </summary>
public sealed class ReferentialChangedIntegrationEventHandler(IProfessionalRepository professionals, IUnitOfWork unitOfWork, ILogger<ReferentialChangedIntegrationEventHandler> logger)
    : IIntegrationEventHandler<ReferentialChangedIntegrationEvent>
{
    public async Task HandleAsync(ReferentialChangedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        if (integrationEvent.Kind is not (ReferentialProjection.ProfessionsKind or ReferentialProjection.SpecialtiesKind))
            return;

        var existing = (await professionals.GetReferentialsAsync(integrationEvent.Kind, [integrationEvent.Code], cancellationToken))
            .FirstOrDefault(r => r.Code == integrationEvent.Code);
        var requiresOrder = integrationEvent.RequiresOrderRegistration ?? false;

        if (existing is null)
            await professionals.AddReferentialAsync(
                ReferentialProjection.Create(integrationEvent.Kind, integrationEvent.Code, integrationEvent.Active, requiresOrder, integrationEvent.OccurredOn), cancellationToken);
        else if (!existing.Apply(integrationEvent.Active, requiresOrder, integrationEvent.OccurredOn))
        {
            logger.LogInformation("Referential {Kind}/{Code} event is older than the projection; ignored.", integrationEvent.Kind, integrationEvent.Code);
            return;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
