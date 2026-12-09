using Healthy.Shared.Domain.Common;

namespace Healthy.Notification.Domain.Entities;

/// <summary>
/// Trace d'un e-mail envoyé : clé d'idempotence métier <c>(SourceEventId, Template, Recipient)</c> qui garantit un seul e-mail par événement et par destinataire
/// au rejeu. Ne contient <b>aucune adresse ni contenu</b> : le destinataire est une clé opaque (identifiant du professionnel, de l'appartenance ou <c>verification-team</c>).
/// </summary>
public sealed class EmailDelivery : Entity
{
    private EmailDelivery()
    {
    }

    /// <summary>Identifiant de l'événement d'intégration à l'origine de l'e-mail.</summary>
    public Guid SourceEventId { get; private set; }

    /// <summary>Code du gabarit utilisé.</summary>
    public string Template { get; private set; } = string.Empty;

    /// <summary>Clé opaque du destinataire.</summary>
    public string Recipient { get; private set; } = string.Empty;

    /// <summary>Date (UTC) de l'envoi.</summary>
    public DateTime SentAt { get; private set; }

    /// <summary>Crée la trace d'un envoi.</summary>
    public static EmailDelivery Create(Guid sourceEventId, string template, string recipient, DateTime sentAt) => new()
    {
        SourceEventId = sourceEventId,
        Template = template,
        Recipient = recipient,
        SentAt = sentAt
    };
}
