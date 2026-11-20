namespace Healthy.Shared.Application.Common;

/// <summary>
/// Échec définitif du traitement d'un événement d'intégration : le payload n'est jamais guérissable (par exemple une erreur de validation).
/// Le consommateur envoie le message directement en file morte (<c>&lt;file&gt;.dlq</c>), sans retry différé.
/// Un échec potentiellement transitoire (par exemple un <c>NotFound</c> dû au désordre des événements) lève une exception ordinaire.
/// </summary>
public sealed class PermanentIntegrationEventException : Exception
{
    /// <summary>Crée l'exception avec un message.</summary>
    public PermanentIntegrationEventException(string message)
        : base(message)
    {
    }

    /// <summary>Crée l'exception avec un message et l'exception d'origine.</summary>
    public PermanentIntegrationEventException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
