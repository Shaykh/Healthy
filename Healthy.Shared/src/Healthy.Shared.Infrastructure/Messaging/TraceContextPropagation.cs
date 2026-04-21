using System.Diagnostics;
using RabbitMQ.Client;

namespace Healthy.Shared.Infrastructure.Messaging;

/// <summary>
/// W3C trace context propagation for RabbitMQ message headers so distributed traces continue across publish/consume.
/// </summary>
internal static class TraceContextPropagation
{
    /// <summary>
    /// ActivitySource for RabbitMQ publish/consume spans. Register in OpenTelemetry with AddSource(MessagingActivitySourceName).
    /// </summary>
    internal const string MessagingActivitySourceName = "Healthy.Shared.Infrastructure.Messaging";
    internal static readonly ActivitySource MessagingActivitySource = new(MessagingActivitySourceName, "1.0.0");

    private const string TraceParentHeader = "traceparent";
    private const string TraceStateHeader = "tracestate";

    /// <summary>
    /// Injects the current activity's trace context into the RabbitMQ message properties headers.
    /// Call before publishing.
    /// </summary>
    public static void Inject(IBasicProperties properties)
    {
        var activity = Activity.Current;
        if (activity == null)
            return;

        properties.Headers ??= new Dictionary<string, object?>();
        var traceParent = activity.Id ?? string.Empty;
        properties.Headers[TraceParentHeader] = System.Text.Encoding.UTF8.GetBytes(traceParent);
        if (!string.IsNullOrEmpty(activity.TraceStateString))
            properties.Headers[TraceStateHeader] = System.Text.Encoding.UTF8.GetBytes(activity.TraceStateString);
    }

    /// <summary>
    /// Tries to parse W3C traceparent and optional tracestate strings into an ActivityContext.
    /// Used when restoring trace context (e.g. from outbox) before publishing.
    /// </summary>
    public static bool TryParse(string? traceParent, string? traceState, out ActivityContext context)
    {
        context = default;
        if (string.IsNullOrWhiteSpace(traceParent))
            return false;

        var parts = traceParent.Trim().Split('-');
        if (parts.Length < 4 || parts[0] != "00")
            return false;
        if (parts[1].Length != 32 || parts[2].Length != 16)
            return false;

        try
        {
            var traceId = ActivityTraceId.CreateFromString(parts[1].AsSpan());
            var spanId = ActivitySpanId.CreateFromString(parts[2].AsSpan());
            var flags = parts[3].Length == 2 && parts[3] == "01"
                ? ActivityTraceFlags.Recorded
                : ActivityTraceFlags.None;
            context = new ActivityContext(traceId, spanId, flags, traceState?.Trim());
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Tries to extract trace context from RabbitMQ message headers and create an ActivityContext.
    /// Returns true if traceparent was present and valid.
    /// </summary>
    public static bool TryExtract(IReadOnlyBasicProperties properties, out ActivityContext context)
    {
        context = default;
        if (properties?.Headers == null || !properties.Headers.TryGetValue(TraceParentHeader, out var traceParentObj))
            return false;

        var traceParent = traceParentObj is byte[] bytes
            ? System.Text.Encoding.UTF8.GetString(bytes)
            : traceParentObj?.ToString();

        string? traceState = null;
        if (properties.Headers.TryGetValue(TraceStateHeader, out var traceStateObj))
        {
            traceState = traceStateObj is byte[] tsBytes
                ? System.Text.Encoding.UTF8.GetString(tsBytes)
                : traceStateObj?.ToString();
        }

        return TryParse(traceParent, traceState, out context);
    }
}
