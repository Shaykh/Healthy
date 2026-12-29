using System.Security.Cryptography;
using Healthy.Payment.Application.Ports;
using Healthy.Payment.Application.Services;
using Healthy.Payment.Domain;
using Healthy.Payment.Domain.Repositories;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Payment.Application.Commands.ReceivePaymentNotification;

/// <summary>
/// Une notification valide ne fait que déclencher la vérification serveur (RG-061). Rejouée ou de référence inconnue : acceptée, sans effet. Le corps n'est pas conservé, son
/// empreinte seulement (D13).
/// </summary>
public sealed class ReceivePaymentNotificationCommandHandler(
    IPaymentProvider provider,
    IPaymentRepository payments,
    IPaymentSettlement settlement,
    IPaymentSystemAccess systemAccess,
    PaymentMetrics metrics) : ICommandHandler<ReceivePaymentNotificationCommand, Result>
{
    public async Task<Result> HandleAsync(ReceivePaymentNotificationCommand command, CancellationToken cancellationToken)
    {
        if (!string.Equals(command.Provider, provider.Code, StringComparison.Ordinal))
            return Result.Failure(PaymentErrors.UnknownProvider());

        var verification = provider.VerifyWebhook(command.Signature, command.Timestamp, command.Body);
        if (verification.Outcome != WebhookOutcome.Valid)
        {
            metrics.WebhookRejected.Add(1);
            return Result.Failure(verification.Outcome == WebhookOutcome.InvalidSignature ? PaymentErrors.InvalidSignature() : PaymentErrors.InvalidNotification());
        }

        PaymentKey? key;
        using (systemAccess.Begin(PaymentSystemReason.NotificationLookup))
            key = await payments.FindKeyAsync(verification.ProviderReference!, verification.MerchantReference, cancellationToken);

        if (key is not null)
            await settlement.CheckAsync(
                key, TransitionSource.Webhook, Convert.ToHexStringLower(SHA256.HashData(command.Body)), verification.ProviderReference, cancellationToken);

        return Result.Success();
    }
}
