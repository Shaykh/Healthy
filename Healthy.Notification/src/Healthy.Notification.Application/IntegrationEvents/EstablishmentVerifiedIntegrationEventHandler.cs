using Healthy.Notification.Application.Email;
using Healthy.Notification.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.IntegrationEvents.Directory;
using Microsoft.Extensions.Logging;

namespace Healthy.Notification.Application.IntegrationEvents;

/// <summary>
/// Prévient les administrateurs d'un établissement vérifié (<c>directory.establishment-verified</c>, republié à la levée d'une suspension) (D8). L'établissement est nommé grâce au champ <c>Name</c> de l'événement.
/// </summary>
public sealed class EstablishmentVerifiedIntegrationEventHandler(
    IEstablishmentContextAccessor contextAccessor,
    IEmailProjectionRepository projections,
    IEmailDispatcher dispatcher,
    ILogger<EstablishmentVerifiedIntegrationEventHandler> logger) : IIntegrationEventHandler<EstablishmentVerifiedIntegrationEvent>
{
    public Task HandleAsync(EstablishmentVerifiedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default) =>
        EstablishmentAdminEmails.SendAsync(
            contextAccessor, projections, dispatcher, logger, integrationEvent, EmailTemplateCodes.EstablishmentVerified, EmailTemplates.EstablishmentVerified(integrationEvent.Name), cancellationToken);
}
