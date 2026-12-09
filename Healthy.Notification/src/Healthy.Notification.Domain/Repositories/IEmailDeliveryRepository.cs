using Healthy.Notification.Domain.Entities;

namespace Healthy.Notification.Domain.Repositories;

/// <summary>Journal des e-mails envoyés (idempotence au rejeu).</summary>
public interface IEmailDeliveryRepository
{
    /// <summary>Indique si l'e-mail identifié par <paramref name="sourceEventId"/>, <paramref name="template"/> et <paramref name="recipient"/> a déjà été envoyé.</summary>
    Task<bool> ExistsAsync(Guid sourceEventId, string template, string recipient, CancellationToken cancellationToken = default);

    /// <summary>Enregistre un envoi.</summary>
    Task AddAsync(EmailDelivery delivery, CancellationToken cancellationToken = default);
}
