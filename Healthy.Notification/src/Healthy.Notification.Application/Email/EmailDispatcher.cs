using Healthy.Notification.Domain.Entities;
using Healthy.Notification.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Microsoft.Extensions.Logging;

namespace Healthy.Notification.Application.Email;

/// <summary>
/// Envoie un e-mail au plus une fois par <c>(événement, gabarit, destinataire)</c> : la trace est écrite après l'envoi réussi. Un échec d'envoi laisse l'exception
/// remonter (reprise puis file morte). L'adresse est masquée dans les journaux ; ni l'objet ni le corps (qui peut porter un jeton) n'y figurent.
/// </summary>
public sealed class EmailDispatcher(
    IEmailSender sender,
    IEmailDeliveryRepository deliveries,
    IUnitOfWork unitOfWork,
    ILogger<EmailDispatcher> logger) : IEmailDispatcher
{
    /// <inheritdoc />
    public async Task<bool> SendOnceAsync(Guid sourceEventId, string template, string recipientKey, string address, RenderedEmail email, CancellationToken cancellationToken = default)
    {
        if (await deliveries.ExistsAsync(sourceEventId, template, recipientKey, cancellationToken))
        {
            logger.LogInformation("Email {Template} already sent for event {EventId} and recipient {Recipient}; skipping (idempotent).", template, sourceEventId, recipientKey);
            return false;
        }

        await sender.SendAsync(new EmailMessage(address, email.Subject, email.Body), cancellationToken);
        await deliveries.AddAsync(EmailDelivery.Create(sourceEventId, template, recipientKey, DateTime.UtcNow), cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Email {Template} sent to {MaskedAddress} (recipient {Recipient}, event {EventId}).", template, MaskedEmail.Mask(address), recipientKey, sourceEventId);
        return true;
    }
}
