namespace Healthy.Notification.Application.Email;

/// <summary>Message électronique à envoyer. Le contenu n'est jamais journalisé.</summary>
/// <param name="To">Adresse du destinataire.</param>
/// <param name="Subject">Objet.</param>
/// <param name="Body">Corps en texte brut.</param>
public sealed record EmailMessage(string To, string Subject, string Body);

/// <summary>Objet et corps d'un e-mail produits par un gabarit (<see cref="EmailTemplates"/>).</summary>
/// <param name="Subject">Objet.</param>
/// <param name="Body">Corps en texte brut.</param>
public sealed record RenderedEmail(string Subject, string Body);
