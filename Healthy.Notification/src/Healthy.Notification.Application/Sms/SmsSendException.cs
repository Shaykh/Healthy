namespace Healthy.Notification.Application.Sms;

/// <summary>Échec d'envoi signalé par un adaptateur, avec un code fermé (<c>DeliveryFailureReasons</c>) : le message du fournisseur n'est ni publié ni journalisé.</summary>
public sealed class SmsSendException(string reasonCode, Exception? innerException = null) : Exception($"SMS delivery failed ({reasonCode}).", innerException)
{
    /// <summary>Code fermé.</summary>
    public string ReasonCode { get; } = reasonCode;
}
