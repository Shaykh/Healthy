namespace Healthy.Notification.Infrastructure.Email;

/// <summary>Configuration de l'envoi d'e-mails (section <c>Email</c>).</summary>
public sealed class EmailOptions
{
    /// <summary>Nom de la section de configuration.</summary>
    public const string SectionName = "Email";

    /// <summary>Fournisseur : <c>Smtp</c> (défaut) ou <c>Simulator</c> (mémoire ; refusé en Production).</summary>
    public string Provider { get; set; } = "Smtp";

    /// <summary>Adresse d'expédition.</summary>
    public string FromAddress { get; set; } = "noreply@seneya.local";

    /// <summary>Nom d'expédition affiché.</summary>
    public string FromName { get; set; } = "Seneya";

    /// <summary>Paramètres du serveur SMTP (<c>Email:Smtp</c>).</summary>
    public SmtpOptions Smtp { get; set; } = new();
}

/// <summary>Paramètres du serveur SMTP (<c>Email:Smtp</c>).</summary>
public sealed class SmtpOptions
{
    /// <summary>Serveur SMTP (<c>mailpit</c> en développement).</summary>
    public string? Host { get; set; }

    /// <summary>Port SMTP.</summary>
    public int Port { get; set; } = 1025;

    /// <summary>Négocie STARTTLS (désactivé pour Mailpit, activé en production).</summary>
    public bool UseStartTls { get; set; }

    /// <summary>Compte SMTP (facultatif ; jamais journalisé).</summary>
    public string? Username { get; set; }

    /// <summary>Mot de passe SMTP (facultatif ; jamais journalisé).</summary>
    public string? Password { get; set; }
}
