using Healthy.Notification.Application.Email;
using Healthy.Notification.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.IntegrationEvents;
using Microsoft.Extensions.Logging;

namespace Healthy.Notification.Application.IntegrationEvents;

/// <summary>
/// Envoie un e-mail à chaque administrateur actif de l'établissement de l'événement. Le contexte d'établissement est positionné pour lire <c>establishment_admins</c>
/// (RLS) ; un administrateur sans coordonnées projetées est ignoré avec un avertissement (les autres reçoivent le message).
/// </summary>
internal static class EstablishmentAdminEmails
{
    public static async Task SendAsync(
        IEstablishmentContextAccessor contextAccessor,
        IEmailProjectionRepository projections,
        IEmailDispatcher dispatcher,
        ILogger logger,
        IntegrationEvent integrationEvent,
        string template,
        RenderedEmail email,
        CancellationToken cancellationToken)
    {
        if (integrationEvent.EstablishmentId is not { } establishmentId)
            throw new PermanentIntegrationEventException($"{integrationEvent.GetType().Name} carries no establishment.");

        using (contextAccessor.Use(establishmentId))
        {
            var adminIds = await projections.GetActiveAdminProfessionalIdsAsync(establishmentId, cancellationToken);
            foreach (var professionalId in adminIds)
            {
                var contact = await projections.GetContactAsync(professionalId, cancellationToken);
                if (contact is null)
                {
                    logger.LogWarning("No contact projected for administrator {ProfessionalId} of establishment {EstablishmentId}; email {Template} skipped.", professionalId, establishmentId, template);
                    continue;
                }

                await dispatcher.SendOnceAsync(integrationEvent.EventId, template, professionalId.ToString(), contact.Email, email, cancellationToken);
            }
        }
    }
}
