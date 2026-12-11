using Healthy.Notification.Application.Email;
using Healthy.Shared.Application.Common;
using Healthy.Shared.IntegrationEvents.Directory;

namespace Healthy.Notification.Application.IntegrationEvents;

/// <summary>
/// Alerte l'équipe de vérification (<c>Notification:VerificationTeamEmail</c>) de la soumission d'un établissement (<c>directory.establishment-submitted</c>, D8).
/// Sans adresse configurée, aucune alerte n'est envoyée.
/// </summary>
public sealed class EstablishmentSubmittedIntegrationEventHandler(IVerificationTeamAddress team, IEmailDispatcher dispatcher)
    : IIntegrationEventHandler<EstablishmentSubmittedIntegrationEvent>
{
    public async Task HandleAsync(EstablishmentSubmittedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(team.Address))
            return;

        await dispatcher.SendOnceAsync(
            integrationEvent.EventId, EmailTemplateCodes.VerificationAlertEstablishment, EmailTemplateCodes.VerificationTeamRecipient, team.Address,
            EmailTemplates.VerificationAlertEstablishment(), cancellationToken);
    }
}
