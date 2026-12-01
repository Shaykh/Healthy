namespace Healthy.Shared.Infrastructure.Outbox;

/// <summary>
/// Configuration du processeur d'outbox (politique d'échec de publication et interrogation périodique).
/// Liée à la section de configuration <c>OutboxProcessor</c>.
/// </summary>
public sealed class OutboxProcessorOptions
{
    /// <summary>
    /// Taille de lot maximale autorisée. Les valeurs de <see cref="BatchSize"/> supérieures sont plafonnées pour éviter une pression sur la mémoire et sur les verrous.
    /// </summary>
    public const int MaxBatchSize = 100;

    /// <summary>
    /// Nombre maximal de tentatives de publication par message. Au-delà de ces échecs, le message n'est plus retenté (il reste dans l'outbox avec <c>Error</c> renseignée, pour l'exploitation).
    /// Défaut 0 = nombre de tentatives illimité.
    /// </summary>
    public int MaxPublishAttempts { get; set; }

    /// <summary>
    /// Taille de lot à la lecture des messages en attente (plafonnée à <see cref="MaxBatchSize"/>). Défaut 50.
    /// </summary>
    public int BatchSize { get; set; } = 50;

    /// <summary>
    /// Secondes entre deux itérations d'interrogation. Défaut 5.
    /// </summary>
    public int IntervalSeconds { get; set; } = 5;

    /// <summary>
    /// Durée du bail (secondes) pris sur les lignes réservées par un lot. Elle doit être strictement positive (validée au démarrage du processeur).
    /// Le processeur ne publie une ligne que s'il reste au moins la moitié du bail depuis la réservation ; sinon il arrête le lot
    /// et les lignes restantes sont reprises à l'expiration du bail. Défaut 60.
    /// </summary>
    public int LeaseSeconds { get; set; } = 60;
}
