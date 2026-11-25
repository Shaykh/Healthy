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

    /// <summary>Name of the request/operation (e.g. command or query type name).</summary>
    public const string RequestName = "RequestName";

    /// <summary>Unique ID for the current request/operation (e.g. one per handler execution).</summary>
    public const string RequestId = "RequestId";

    /// <summary>Elapsed time in milliseconds.</summary>
    public const string ElapsedMilliseconds = "ElapsedMilliseconds";

    /// <summary>Domain or integration event type name.</summary>
    public const string EventType = "EventType";

    /// <summary>Message ID (e.g. from RabbitMQ).</summary>
    public const string MessageId = "MessageId";
}
