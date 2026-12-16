namespace Healthy.Notification.Application.Sms;

/// <summary>SMS à envoyer. Le numéro et le texte ne sont jamais journalisés.</summary>
/// <param name="To">Numéro du destinataire, au format E.164.</param>
/// <param name="Text">Texte (ASCII, 160 caractères au plus).</param>
public sealed record SmsMessage(string To, string Text);
