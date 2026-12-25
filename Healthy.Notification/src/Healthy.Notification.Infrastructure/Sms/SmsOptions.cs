namespace Healthy.Notification.Infrastructure.Sms;

/// <summary>Configuration de l'envoi de SMS (section <c>Sms</c>). Le serveur SMTP du simulateur Mailpit est celui des e-mails (<c>Email:Smtp</c>).</summary>
public sealed class SmsOptions
{
    /// <summary>Nom de la section de configuration.</summary>
    public const string SectionName = "Sms";

    /// <summary>Domaine du destinataire du simulateur Mailpit : un SMS au <c>+225 07 00 00 00 01</c> est déposé pour <c>2250700000001@sms.seneya.local</c>.</summary>
    public const string SimulatedRecipientDomain = "sms.seneya.local";

    /// <summary>
    /// Fournisseur : <c>Mailpit</c> (défaut : le simulateur dépose chaque SMS dans Mailpit) ou <c>Simulator</c> (mémoire ; refusé en Production). Aucun adaptateur HTTP d'agrégateur
    /// à l'itération 13 (contrat inconnu, point ouvert 3).
    /// </summary>
    public string Provider { get; set; } = "Mailpit";

    /// <summary>Échec simulé de tous les envois (recette) : <c>none</c> (défaut), <c>provider_error</c>, <c>timeout</c> ou <c>invalid_recipient</c>. Refusé en Production.</summary>
    public string FailureMode { get; set; } = "none";
}
