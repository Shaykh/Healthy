using Healthy.Notification.Application.Email;
using Healthy.Notification.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.IntegrationEvents.Staff;

namespace Healthy.Notification.Application.IntegrationEvents;

/// <summary>
/// Envoie l'e-mail « profil refusé » avec le motif (<c>staff.professional-rejected</c>, RG-014) au professionnel, par son adresse projetée (D8). Sans coordonnées projetées, le message est repris puis placé en file morte.
/// </summary>
public sealed class ProfessionalRejectedIntegrationEventHandler(IEmailProjectionRepository projections, IEmailDispatcher dispatcher)
    : IIntegrationEventHandler<ProfessionalRejectedIntegrationEvent>
{
    public async Task HandleAsync(ProfessionalRejectedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        var contact = await ProfessionalContactEmail.RequireAsync(projections, integrationEvent.ProfessionalId, cancellationToken);
        await ProfessionalContactEmail.SendAsync(dispatcher, integrationEvent.EventId, EmailTemplateCodes.ProfessionalRejected, contact, EmailTemplates.ProfessionalRejected(contact.FirstName, integrationEvent.Reason), cancellationToken);
    }
}
