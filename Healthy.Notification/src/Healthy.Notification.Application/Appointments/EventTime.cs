namespace Healthy.Notification.Application.Appointments;

/// <summary>Instant d'un événement ramené à la précision de PostgreSQL (microseconde), pour que les clés d'idempotence relues soient égales à celles écrites.</summary>
internal static class EventTime
{
    public static DateTime Truncate(DateTime value) =>
        new(value.Ticks - value.Ticks % TimeSpan.TicksPerMicrosecond, DateTimeKind.Utc);
}
