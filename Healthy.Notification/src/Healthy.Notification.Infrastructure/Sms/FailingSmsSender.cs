using Healthy.Notification.Application.Sms;
using Healthy.Notification.Domain.Scheduling;

namespace Healthy.Notification.Infrastructure.Sms;

/// <summary>Mode d'échec du simulateur (<c>Sms:FailureMode</c>, recette) : tout envoi échoue avec le code choisi. Refusé en Production.</summary>
public sealed class FailingSmsSender(string reasonCode) : ISmsSender
{
    /// <summary>Codes acceptés par <c>Sms:FailureMode</c> (en plus de <c>none</c>).</summary>
    public static readonly IReadOnlyList<string> Modes =
        [DeliveryFailureReasons.ProviderError, DeliveryFailureReasons.Timeout, DeliveryFailureReasons.InvalidRecipient];

    public Task SendAsync(SmsMessage message, CancellationToken cancellationToken = default) =>
        Task.FromException(new SmsSendException(reasonCode));
}
