using Healthy.Notification.Application.Email;
using Healthy.Notification.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.IntegrationEvents.Directory;
using Microsoft.Extensions.Logging;

namespace Healthy.Notification.Application.IntegrationEvents;

/// <summary>
/// Prévient les administrateurs d'un établissement suspendu avec le motif (<c>directory.establishment-suspended</c>, RG-015) (D8). L'établissement est nommé grâce au champ <c>Name</c> de l'événement.
/// </summary>
public sealed class EstablishmentSuspendedIntegrationEventHandler(
    IEstablishmentContextAccessor contextAccessor,
    IEmailProjectionRepository projections,
    IEmailDispatcher dispatcher,
    ILogger<EstablishmentSuspendedIntegrationEventHandler> logger) : IIntegrationEventHandler<EstablishmentSuspendedIntegrationEvent>
{
    public Task HandleAsync(EstablishmentSuspendedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default) =>
        EstablishmentAdminEmails.SendAsync(
            contextAccessor, projections, dispatcher, logger, integrationEvent, EmailTemplateCodes.EstablishmentSuspended, EmailTemplates.EstablishmentSuspended(integrationEvent.Name, integrationEvent.Reason, integrationEvent.Until), cancellationToken);
}
