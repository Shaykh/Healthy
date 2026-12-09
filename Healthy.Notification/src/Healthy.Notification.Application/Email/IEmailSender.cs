namespace Healthy.Notification.Application.Email;

/// <summary>
/// Port d'envoi d'e-mails (DAT § 10) : adaptateur SMTP (MailKit) en production, simulateur en mémoire par configuration (<c>Email:Provider</c>).
/// Une exception signale un échec : le message d'intégration est repris puis placé en file morte.
/// </summary>
public interface IEmailSender
{
    /// <summary>Envoie un message.</summary>
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default);
}
