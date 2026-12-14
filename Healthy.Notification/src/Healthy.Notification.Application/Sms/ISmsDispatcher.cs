namespace Healthy.Notification.Application.Sms;

/// <summary>Envoie un SMS au plus une fois par événement, gabarit et destinataire (idempotence au rejeu).</summary>
public interface ISmsDispatcher
{
    /// <summary>Envoie le SMS sauf s'il l'a déjà été, puis écrit la ligne de <c>sms_log</c>.</summary>
    /// <param name="sourceEventId">Identifiant de l'événement d'intégration à l'origine du SMS.</param>
    /// <param name="template">Code du gabarit (<see cref="SmsTemplateCodes"/>).</param>
    /// <param name="recipientKey">Clé opaque du destinataire (jamais le numéro).</param>
    /// <param name="patientId">Identifiant du patient concerné.</param>
    /// <param name="phone">Numéro E.164 du destinataire.</param>
    /// <param name="text">Texte rendu (<see cref="SmsTemplates"/>).</param>
    /// <param name="cancellationToken">Jeton d'annulation.</param>
    /// <returns><see langword="true"/> si le SMS a été envoyé, <see langword="false"/> s'il l'avait déjà été.</returns>
    Task<bool> SendOnceAsync(Guid sourceEventId, string template, string recipientKey, Guid patientId, string phone, string text, CancellationToken cancellationToken = default);

    /// <summary>Indique si le SMS a déjà été envoyé (reprise après purge du contact).</summary>
    Task<bool> WasSentAsync(Guid sourceEventId, string template, string recipientKey, CancellationToken cancellationToken = default);
}
