using Healthy.Notification.Application.Email;
using Healthy.Notification.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.IntegrationEvents.Staff;

namespace Healthy.Notification.Application.IntegrationEvents;

/// <summary>
/// Envoie l'e-mail « profil vérifié » (<c>staff.professional-verified</c>, aussi republié à la levée d'une suspension, D10) au professionnel, par son adresse projetée (D8). Sans coordonnées projetées, le message est repris puis placé en file morte.
/// </summary>
public sealed class ProfessionalVerifiedIntegrationEventHandler(IEmailProjectionRepository projections, IEmailDispatcher dispatcher)
    : IIntegrationEventHandler<ProfessionalVerifiedIntegrationEvent>
{
    public async Task HandleAsync(ProfessionalVerifiedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        var contact = await ProfessionalContactEmail.RequireAsync(projections, integrationEvent.ProfessionalId, cancellationToken);
        await ProfessionalContactEmail.SendAsync(dispatcher, integrationEvent.EventId, EmailTemplateCodes.ProfessionalVerified, contact, EmailTemplates.ProfessionalVerified(contact.FirstName), cancellationToken);
    }
}
