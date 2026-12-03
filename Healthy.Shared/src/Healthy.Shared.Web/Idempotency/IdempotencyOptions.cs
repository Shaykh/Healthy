namespace Healthy.Shared.Web.Idempotency;

/// <summary>Options de l'idempotence des écritures (D8), section de configuration <c>Idempotency</c>.</summary>
public sealed class IdempotencyOptions
{
    /// <summary>Nom de la section de configuration.</summary>
    public const string SectionName = "Idempotency";

    /// <summary>En-tête qui porte la clé d'idempotence (UUID).</summary>
    public const string HeaderName = "Idempotency-Key";

    /// <summary>En-tête ajouté à une réponse rejouée.</summary>
    public const string ReplayedHeaderName = "Idempotency-Replayed";

    /// <summary>Durée de la réservation d'une clé pendant l'exécution (secondes). Défaut : 60.</summary>
    public int ReservationTtlSeconds { get; set; } = 60;

    /// <summary>Durée de conservation de la réponse d'une requête terminée (heures). Défaut : 24.</summary>
    public int ResponseRetentionHours { get; set; } = 24;

    /// <summary>Durée de réservation sous forme de <see cref="TimeSpan"/>.</summary>
    public TimeSpan ReservationTtl => TimeSpan.FromSeconds(ReservationTtlSeconds);

    /// <summary>Durée de conservation de la réponse sous forme de <see cref="TimeSpan"/>.</summary>
    public TimeSpan ResponseRetention => TimeSpan.FromHours(ResponseRetentionHours);
}
