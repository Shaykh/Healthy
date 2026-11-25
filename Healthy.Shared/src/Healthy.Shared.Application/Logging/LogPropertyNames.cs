namespace Healthy.Shared.Application.Logging;

/// <summary>
/// Standard property names for structured logging. Use these in log message templates
/// so that correlation ID, request/operation identifiers, and other key fields are
/// consistent across APIs and sinks (e.g. Elasticsearch, Seq).
/// </summary>
public static class LogPropertyNames
{
    /// <summary>Correlation ID for the current request or message (e.g. X-Correlation-ID).</summary>
    public const string CorrelationId = "CorrelationId";

    /// <summary>Nom de la requête ou de l'opération (par exemple le nom du type de la commande ou de la requête).</summary>
    public const string RequestName = "RequestName";

    /// <summary>Identifiant unique de la requête ou de l'opération (un par exécution de gestionnaire).</summary>
    public const string RequestId = "RequestId";

    /// <summary>Elapsed time in milliseconds.</summary>
    public const string ElapsedMilliseconds = "ElapsedMilliseconds";

    /// <summary>Domain or integration event type name.</summary>
    public const string EventType = "EventType";

    /// <summary>Message ID (e.g. from RabbitMQ).</summary>
    public const string MessageId = "MessageId";
}
