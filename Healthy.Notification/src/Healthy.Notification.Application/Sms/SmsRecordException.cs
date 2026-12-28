namespace Healthy.Notification.Application.Sms;

/// <summary>
/// Le SMS a été remis au fournisseur mais sa trace (<c>sms_log</c>) n'a pas pu être écrite : à ne pas compter comme un échec d'envoi. Sans nouvelle écriture réussie,
/// le rejeu renverra le SMS.
/// </summary>
public sealed class SmsRecordException(Exception innerException) : Exception("The SMS was sent but could not be recorded.", innerException);
