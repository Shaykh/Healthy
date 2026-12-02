namespace Healthy.Shared.Application.Logging;

/// <summary>
/// Noms standard des propriétés de journalisation structurée. À utiliser dans les gabarits de message de log
/// afin que l'identifiant de corrélation, les identifiants de requête ou d'opération et les autres champs clés
/// restent cohérents entre les API et les destinations de logs (par exemple Elasticsearch, Seq).
/// </summary>
public static class LogPropertyNames
{
    /// <summary>Identifiant de corrélation de la requête ou du message courant (par exemple <c>X-Correlation-ID</c>).</summary>
    public const string CorrelationId = "CorrelationId";

    /// <summary>Nom de la requête ou de l'opération (par exemple le nom du type de la commande ou de la requête).</summary>
    public const string RequestName = "RequestName";

    /// <summary>Identifiant unique de la requête ou de l'opération (un par exécution de handler).</summary>
    public const string RequestId = "RequestId";

    /// <summary>Durée écoulée, en millisecondes.</summary>
    public const string ElapsedMilliseconds = "ElapsedMilliseconds";

    /// <summary>Nom du type de l'événement de domaine ou d'intégration.</summary>
    public const string EventType = "EventType";

    /// <summary>Identifiant du message (par exemple celui de RabbitMQ).</summary>
    public const string MessageId = "MessageId";
}
