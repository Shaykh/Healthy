using System.Diagnostics;
using RabbitMQ.Client;

namespace Healthy.Shared.Infrastructure.Messaging;

/// <summary>
/// Propagation du contexte de trace W3C dans les en-têtes des messages RabbitMQ, afin que les traces distribuées se poursuivent entre la publication et la consommation.
/// </summary>
internal static class TraceContextPropagation
{
    /// <summary>
    /// <c>ActivitySource</c> des spans de publication et de consommation RabbitMQ. À enregistrer dans OpenTelemetry avec <c>AddSource(MessagingActivitySourceName)</c>.
    /// </summary>
    internal const string MessagingActivitySourceName = "Healthy.Shared.Infrastructure.Messaging";
    internal static readonly ActivitySource MessagingActivitySource = new(MessagingActivitySourceName, "1.0.0");

    private const string TraceParentHeader = "traceparent";
    private const string TraceStateHeader = "tracestate";

    /// <summary>
    /// Injecte le contexte de trace de l'activité courante dans les en-têtes des propriétés du message RabbitMQ.
    /// À appeler avant la publication.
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
    /// Tente d'analyser les chaînes W3C <c>traceparent</c> et, facultativement, <c>tracestate</c> en un <c>ActivityContext</c>.
    /// Utilisé pour restaurer le contexte de trace (par exemple depuis l'outbox) avant la publication.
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
    /// Tente d'extraire le contexte de trace des en-têtes du message RabbitMQ et de créer un <c>ActivityContext</c>.
    /// Renvoie <see langword="true"/> si <c>traceparent</c> était présent et valide.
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
