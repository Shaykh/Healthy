using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Payment.Application.Commands.ReceivePaymentNotification;

/// <summary>Notification de l'agrégateur (<c>receivePaymentWebhook</c>, POL-101) : en-têtes et corps bruts.</summary>
public sealed record ReceivePaymentNotificationCommand(string Provider, string? Signature, string? Timestamp, byte[] Body) : ICommand<Result>
{
    /// <summary>Ni corps ni signature dans un texte de diagnostic (D13).</summary>
    public override string ToString() => $"ReceivePaymentNotificationCommand {{ Provider = {Provider} }}";
}
