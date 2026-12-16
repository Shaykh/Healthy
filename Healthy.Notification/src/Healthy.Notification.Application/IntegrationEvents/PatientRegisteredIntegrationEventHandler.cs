using Healthy.Notification.Domain.Entities;
using Healthy.Notification.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.IntegrationEvents.Patient;
using Microsoft.Extensions.Logging;

namespace Healthy.Notification.Application.IntegrationEvents;

/// <summary>
/// Projette <c>patient.registered</c> dans <c>patient_contacts</c> (D8) : aucun SMS de bienvenue. Idempotent : l'identifiant du patient est la clé, et un événement plus
/// ancien que l'état courant est ignoré. Le numéro n'est jamais journalisé.
/// </summary>
public sealed class PatientRegisteredIntegrationEventHandler(
    IPatientContactRepository contacts,
    IUnitOfWork unitOfWork,
    ILogger<PatientRegisteredIntegrationEventHandler> logger) : IIntegrationEventHandler<PatientRegisteredIntegrationEvent>
{
    public async Task HandleAsync(PatientRegisteredIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        if (!await PatientContactProjection.ApplyAsync(contacts, integrationEvent.PatientId, integrationEvent.Phone, integrationEvent.OccurredOn, cancellationToken))
        {
            logger.LogInformation("Contact event for patient {PatientId} is older than the current state; ignored.", integrationEvent.PatientId);
            return;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Contact of patient {PatientId} projected.", integrationEvent.PatientId);
    }
}
