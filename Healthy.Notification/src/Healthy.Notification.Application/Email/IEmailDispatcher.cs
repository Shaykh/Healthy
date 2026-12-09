namespace Healthy.Notification.Application.Email;

/// <summary>Envoie un e-mail au plus une fois par événement, gabarit et destinataire (idempotence au rejeu).</summary>
public interface IEmailDispatcher
{
    /// <summary>Envoie l'e-mail sauf s'il l'a déjà été.</summary>
    /// <param name="sourceEventId">Identifiant de l'événement d'intégration à l'origine de l'e-mail.</param>
    /// <param name="template">Code du gabarit (<see cref="EmailTemplateCodes"/>).</param>
    /// <param name="recipientKey">Clé opaque du destinataire (jamais l'adresse).</param>
    /// <param name="address">Adresse du destinataire.</param>
    /// <param name="email">Contenu rendu.</param>
    /// <param name="cancellationToken">Jeton d'annulation.</param>
    /// <returns><see langword="true"/> si l'e-mail a été envoyé, <see langword="false"/> s'il l'avait déjà été.</returns>
    Task<bool> SendOnceAsync(Guid sourceEventId, string template, string recipientKey, string address, RenderedEmail email, CancellationToken cancellationToken = default);
}
