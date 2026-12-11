using Healthy.Notification.Application.Email;
using Healthy.Shared.Application.Common;
using Healthy.Shared.IntegrationEvents.Staff;

namespace Healthy.Notification.Application.IntegrationEvents;

/// <summary>
/// Envoie l'e-mail d'invitation (<c>staff.member-invited</c>, D8) à l'adresse portée par l'événement. Le lien (jeton) et l'adresse ne sont jamais journalisés.
/// </summary>
public sealed class MemberInvitedIntegrationEventHandler(IEmailDispatcher dispatcher) : IIntegrationEventHandler<MemberInvitedIntegrationEvent>
{
    public async Task HandleAsync(MemberInvitedIntegrationEvent integrationEvent, CancellationToken cancellationToken = default)
    {
        var email = EmailTemplates.MemberInvitation(integrationEvent.InvitationLink, integrationEvent.ExpiresAt, integrationEvent.Roles);
        await dispatcher.SendOnceAsync(
            integrationEvent.EventId, EmailTemplateCodes.MemberInvitation, integrationEvent.MembershipId.ToString(), integrationEvent.Email, email, cancellationToken);
    }
}
