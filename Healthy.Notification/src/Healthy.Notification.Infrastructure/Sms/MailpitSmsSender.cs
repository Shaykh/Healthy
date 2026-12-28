using Healthy.Notification.Application.Sms;
using Healthy.Notification.Domain.Scheduling;
using Healthy.Notification.Infrastructure.Email;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;
using MimeKit.Text;

namespace Healthy.Notification.Infrastructure.Sms;

/// <summary>
/// Simulateur de SMS (<c>Sms:Provider</c> = <c>Mailpit</c>, D8) : dépose chaque SMS dans Mailpit par SMTP (serveur <c>Email:Smtp</c>), destinataire
/// <c>&lt;numéro E.164 sans « + »&gt;@sms.seneya.local</c>, objet « SMS », texte brut. Le numéro et le texte ne sont jamais journalisés ; toute erreur remonte à
/// l'appelant (reprise puis file morte). Aucun SMS réel n'est envoyé.
/// </summary>
public sealed class MailpitSmsSender : ISmsSender
{
    private readonly EmailOptions _options;

    /// <summary>Crée l'adaptateur ; <c>Email:Smtp:Host</c> est exigé (démarrage en échec sinon).</summary>
    public MailpitSmsSender(IOptions<EmailOptions> options)
    {
        _options = options.Value;
        if (string.IsNullOrWhiteSpace(_options.Smtp.Host))
            throw new InvalidOperationException("Email:Smtp:Host is required when Sms:Provider is 'Mailpit'.");
    }

    /// <summary>Adresse de dépôt d'un numéro : chiffres seuls (sans « + », espaces ni séparateurs) à la place de la partie locale.</summary>
    public static string ToRecipientAddress(string phone) =>
        $"{new string(phone.Where(char.IsDigit).ToArray())}@{SmsOptions.SimulatedRecipientDomain}";

    /// <inheritdoc />
    public async Task SendAsync(SmsMessage message, CancellationToken cancellationToken = default)
    {
        var smtp = _options.Smtp;
        var mime = new MimeMessage();
        mime.From.Add(new MailboxAddress(_options.FromName, _options.FromAddress));
        mime.To.Add(MailboxAddress.Parse(ToRecipientAddress(message.To)));
        mime.Subject = "SMS";
        mime.Body = new TextPart(TextFormat.Plain) { Text = message.Text };

        try
        {
            using var client = new SmtpClient();
            await client.ConnectAsync(smtp.Host!, smtp.Port, smtp.UseStartTls ? SecureSocketOptions.StartTls : SecureSocketOptions.None, cancellationToken);
            if (!string.IsNullOrEmpty(smtp.Username))
                await client.AuthenticateAsync(smtp.Username, smtp.Password ?? string.Empty, cancellationToken);
            await client.SendAsync(mime, cancellationToken);
            await client.DisconnectAsync(true, cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            // Code fermé seulement : le message du fournisseur peut porter l'adresse, donc le numéro.
            var reason = exception is TimeoutException or OperationCanceledException ? DeliveryFailureReasons.Timeout : DeliveryFailureReasons.ProviderError;
            throw new SmsSendException(reason, exception);
        }
    }
}
