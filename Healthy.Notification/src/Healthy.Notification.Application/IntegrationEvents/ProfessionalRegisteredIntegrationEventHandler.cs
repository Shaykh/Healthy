using Healthy.Notification.Domain.Entities;
using Healthy.Notification.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.IntegrationEvents.Staff;
using Microsoft.Extensions.Logging;

namespace Healthy.Notification.Application.IntegrationEvents;

/// <summary>
/// Projette <c>staff.professional-registered</c> dans <c>professional_contacts</c> (D8) : aucun e-mail n'est envoyé. Idempotent : l'identifiant du professionnel est
/// la clé, et un événement plus ancien que l'état courant est ignoré. L'adresse n'est jamais journalisée.
/// </summary>
public sealed class ProfessionalRegisteredIntegrationEventHandler(
    IEmailProjectionRepository projections,
    IUnitOfWork unitOfWork,
    ILogger<ProfessionalRegisteredIntegrationEventHandler> logger) : IIntegrationEventHandler<ProfessionalRegisteredIntegrationEvent>
{
    public async Task HandleAsync(ProfessionalRegisteredIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        var existing = await projections.GetContactAsync(integrationEvent.ProfessionalId, cancellationToken);
        if (existing is null)
        {
            await projections.AddContactAsync(
                ProfessionalContact.Create(integrationEvent.ProfessionalId, integrationEvent.Email, integrationEvent.FirstName, integrationEvent.LastName, integrationEvent.OccurredOn),
                cancellationToken);
        }
        else if (!existing.Apply(integrationEvent.Email, integrationEvent.FirstName, integrationEvent.LastName, integrationEvent.OccurredOn))
        {
            logger.LogInformation("Contact event for professional {ProfessionalId} is older than the current state; ignored.", integrationEvent.ProfessionalId);
            return;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Contact of professional {ProfessionalId} projected.", integrationEvent.ProfessionalId);
    }
}
