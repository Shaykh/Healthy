using Healthy.Notification.Domain.Entities;
using Healthy.Notification.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Microsoft.Extensions.Logging;

namespace Healthy.Notification.Application.Sms;

/// <summary>
/// Envoie un SMS au plus une fois par <c>(événement, gabarit, destinataire)</c> : la ligne de <c>sms_log</c> est écrite après l'envoi réussi. Un échec d'envoi laisse
/// l'exception remonter (reprise puis file morte). Le numéro est masqué dans les journaux ; le texte n'y figure jamais.
/// </summary>
public sealed class SmsDispatcher(
    ISmsSender sender,
    IPatientContactRepository repository,
    IUnitOfWork unitOfWork,
    ILogger<SmsDispatcher> logger) : ISmsDispatcher
{
    /// <inheritdoc />
    public async Task<bool> SendOnceAsync(Guid sourceEventId, string template, string recipientKey, Guid patientId, string phone, string text, CancellationToken cancellationToken = default)
    {
        var masked = MaskedPhone.Mask(phone);
        if (await repository.SmsExistsAsync(sourceEventId, template, recipientKey, cancellationToken))
        {
            logger.LogInformation("SMS {Template} already sent for event {EventId} and recipient {Recipient}; skipping (idempotent).", template, sourceEventId, recipientKey);
            return false;
        }

        try
        {
            await sender.SendAsync(new SmsMessage(phone, text), cancellationToken);
        }
        catch (Exception exception)
        {
            logger.LogWarning("SMS {Template} to {MaskedPhone} failed for event {EventId} ({ExceptionType}); the message will be retried.", template, masked, sourceEventId, exception.GetType().Name);
            throw;
        }

        try
        {
            // Le SMS est parti : la trace s'écrit même si l'appel est annulé, sinon le rejeu l'enverrait de nouveau.
            await repository.AddSmsAsync(SmsLog.Sent(sourceEventId, template, recipientKey, patientId, masked, DateTime.UtcNow), CancellationToken.None);
            await unitOfWork.SaveChangesAsync(CancellationToken.None);
        }
        catch (Exception exception)
        {
            throw new SmsRecordException(exception);
        }

        logger.LogInformation("SMS {Template} sent to {MaskedPhone} (recipient {Recipient}, event {EventId}).", template, masked, recipientKey, sourceEventId);
        return true;
    }

    /// <inheritdoc />
    public Task<bool> WasSentAsync(Guid sourceEventId, string template, string recipientKey, CancellationToken cancellationToken = default) =>
        repository.SmsExistsAsync(sourceEventId, template, recipientKey, cancellationToken);
}
