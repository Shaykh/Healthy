using Healthy.Notification.Application.Email;
using Healthy.Notification.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.IntegrationEvents.Staff;

namespace Healthy.Notification.Application.IntegrationEvents;

/// <summary>
/// Envoie l'e-mail « professionnel suspendu » avec le motif (<c>staff.professional-suspended</c>, RG-015) au professionnel, par son adresse projetée (D8). Sans coordonnées projetées, le message est repris puis placé en file morte.
/// </summary>
public sealed class ProfessionalSuspendedIntegrationEventHandler(IEmailProjectionRepository projections, IEmailDispatcher dispatcher)
    : IIntegrationEventHandler<ProfessionalSuspendedIntegrationEvent>
{
    public async Task HandleAsync(ProfessionalSuspendedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        var contact = await ProfessionalContactEmail.RequireAsync(projections, integrationEvent.ProfessionalId, cancellationToken);
        await ProfessionalContactEmail.SendAsync(dispatcher, integrationEvent.EventId, EmailTemplateCodes.ProfessionalSuspended, contact, EmailTemplates.ProfessionalSuspended(contact.FirstName, integrationEvent.Reason, integrationEvent.Until), cancellationToken);
    }
}
