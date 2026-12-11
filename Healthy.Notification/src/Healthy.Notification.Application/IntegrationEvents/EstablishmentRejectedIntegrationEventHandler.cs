using Healthy.Notification.Application.Email;
using Healthy.Notification.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.IntegrationEvents.Directory;
using Microsoft.Extensions.Logging;

namespace Healthy.Notification.Application.IntegrationEvents;

/// <summary>
/// Prévient les administrateurs d'un établissement refusé avec le motif (<c>directory.establishment-rejected</c>, RG-014) (D8). L'établissement est nommé grâce au champ <c>Name</c> de l'événement.
/// </summary>
public sealed class EstablishmentRejectedIntegrationEventHandler(
    IEstablishmentContextAccessor contextAccessor,
    IEmailProjectionRepository projections,
    IEmailDispatcher dispatcher,
    ILogger<EstablishmentRejectedIntegrationEventHandler> logger) : IIntegrationEventHandler<EstablishmentRejectedIntegrationEvent>
{
    public Task HandleAsync(EstablishmentRejectedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default) =>
        EstablishmentAdminEmails.SendAsync(
            contextAccessor, projections, dispatcher, logger, integrationEvent, EmailTemplateCodes.EstablishmentRejected, EmailTemplates.EstablishmentRejected(integrationEvent.Name, integrationEvent.Reason), cancellationToken);
}
