using System.Diagnostics.Metrics;

namespace Healthy.Notification.Application.Appointments;

/// <summary>Métriques de Notification (supervision, US-033 c3).</summary>
public sealed class NotificationMetrics : IDisposable
{
    /// <summary>Nom du compteur d'instruments, à exporter par OpenTelemetry.</summary>
    public const string MeterName = "Healthy.Notification";

    public NotificationMetrics()
    {
        Meter = new Meter(MeterName);
        DeliveryFailures = Meter.CreateCounter<long>("notification.delivery.failed", description: "SMS abandoned after the last attempt.");
    }

    /// <summary>Source des instruments.</summary>
    public Meter Meter { get; }

    /// <summary>Envois abandonnés, étiquetés par <c>reason</c> et <c>channel</c>.</summary>
    public Counter<long> DeliveryFailures { get; }

    public void Dispose() => Meter.Dispose();
}
