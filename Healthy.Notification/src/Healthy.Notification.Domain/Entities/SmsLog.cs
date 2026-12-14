using Healthy.Shared.Domain.Common;

namespace Healthy.Notification.Domain.Entities;

/// <summary>
/// Journal d'un SMS envoyé (<c>sms_log</c>, DAT § 10) : clé d'idempotence métier <c>(SourceEventId, Template, Recipient)</c> qui garantit un seul SMS par événement et par
/// destinataire au rejeu. Ne contient <b>ni le numéro en clair ni le texte</b> : le numéro est masqué (deux derniers chiffres), le destinataire est une clé opaque.
/// </summary>
public sealed class SmsLog : Entity
{
    /// <summary>Statut d'un SMS remis au fournisseur.</summary>
    public const string StatusSent = "sent";

    private SmsLog()
    {
    }

    /// <summary>Identifiant de l'événement d'intégration à l'origine du SMS.</summary>
    public Guid SourceEventId { get; private set; }

    /// <summary>Code du gabarit utilisé.</summary>
    public string Template { get; private set; } = string.Empty;

    /// <summary>Clé opaque du destinataire (<c>&lt;patientId&gt;:old</c>, <c>&lt;patientId&gt;:new</c>, <c>&lt;patientId&gt;</c>).</summary>
    public string Recipient { get; private set; } = string.Empty;

    /// <summary>Identifiant du patient concerné.</summary>
    public Guid PatientId { get; private set; }

    /// <summary>Numéro masqué (<c>+***89</c>).</summary>
    public string MaskedPhone { get; private set; } = string.Empty;

    /// <summary>Statut (<see cref="StatusSent"/>).</summary>
    public string Status { get; private set; } = string.Empty;

    /// <summary>Date (UTC) de l'envoi.</summary>
    public DateTime SentAt { get; private set; }

    /// <summary>Crée la trace d'un envoi réussi.</summary>
    public static SmsLog Sent(Guid sourceEventId, string template, string recipient, Guid patientId, string maskedPhone, DateTime sentAt) => new()
    {
        SourceEventId = sourceEventId,
        Template = template,
        Recipient = recipient,
        PatientId = patientId,
        MaskedPhone = maskedPhone,
        Status = StatusSent,
        SentAt = sentAt
    };
}
