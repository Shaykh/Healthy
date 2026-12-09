using Healthy.Notification.Application.Email;
using Healthy.Shared.Application.Common;
using Healthy.Shared.IntegrationEvents.Staff;

namespace Healthy.Notification.Application.IntegrationEvents;

/// <summary>
/// Alerte l'équipe de vérification (<c>Notification:VerificationTeamEmail</c>) de la soumission d'un profil professionnel (<c>staff.professional-submitted</c>, D8).
/// Sans adresse configurée, aucune alerte n'est envoyée.
/// </summary>
public sealed class ProfessionalSubmittedIntegrationEventHandler(IVerificationTeamAddress team, IEmailDispatcher dispatcher)
    : IIntegrationEventHandler<ProfessionalSubmittedIntegrationEvent>
{
    public async Task HandleAsync(ProfessionalSubmittedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(team.Address))
            return;

        await dispatcher.SendOnceAsync(
            integrationEvent.EventId, EmailTemplateCodes.VerificationAlertProfessional, EmailTemplateCodes.VerificationTeamRecipient, team.Address,
            EmailTemplates.VerificationAlertProfessional(), cancellationToken);
    }
}
