namespace Healthy.Shared.Infrastructure.Outbox;

/// <summary>
/// Configuration for the outbox processor (publish failure policy and polling).
/// Bind from "OutboxProcessor" configuration section.
/// </summary>
public sealed class OutboxProcessorOptions
{
    /// <summary>
    /// Maximum allowed batch size. Config values for <see cref="BatchSize"/> above this are capped to avoid memory and lock pressure.
    /// </summary>
    public const int MaxBatchSize = 100;

    /// <summary>
    /// Maximum number of publish attempts per message. After this many failures the message is no longer retried (remains in outbox with Error set for ops).
    /// Default 0 = unlimited retries.
    /// </summary>
    public int MaxPublishAttempts { get; set; }

    /// <summary>
    /// Batch size when reading pending messages (capped at <see cref="MaxBatchSize"/>). Default 50.
    /// </summary>
    public int BatchSize { get; set; } = 50;

    /// <summary>
    /// Seconds between poll iterations. Default 5.
    /// </summary>
    public int IntervalSeconds { get; set; } = 5;

    /// <summary>
    /// Durée du bail (secondes) pris sur les lignes réservées par un lot. Elle doit être strictement positive (validée au démarrage du processeur).
    /// Le processeur ne publie une ligne que s'il reste au moins la moitié du bail depuis la réservation ; sinon il arrête le lot
    /// et les lignes restantes sont reprises à l'expiration du bail. Défaut 60.
    /// </summary>
    public int LeaseSeconds { get; set; } = 60;
}
