namespace Healthy.Shared.Infrastructure.Outbox;

/// <summary>
/// Entité de l'outbox transactionnelle. Stockée dans la même base de données que le contexte du service ;
/// un processeur en arrière-plan la publie vers le courtier de messages et la marque traitée.
/// </summary>
public sealed class OutboxMessage
{
    /// <summary>Identifiant du message ; repris comme <c>MessageId</c> AMQP à la publication.</summary>
    public Guid Id { get; set; }
    /// <summary>Exchange cible de la publication.</summary>
    public string Exchange { get; set; } = null!;
    /// <summary>Routing key de la publication (par exemple <c>patient.created</c>).</summary>
    public string RoutingKey { get; set; } = null!;
    /// <summary>Nom du type de l'événement, pour la désérialisation.</summary>
    public string EventTypeName { get; set; } = null!;
    /// <summary>Payload de l'événement, sérialisé en JSON.</summary>
    public string PayloadJson { get; set; } = null!;
    /// <summary>Date (UTC) de mise en file du message.</summary>
    public DateTime CreatedAtUtc { get; set; }
    /// <summary>Date (UTC) de la publication réussie, ou <see langword="null"/> tant que le message n'est pas publié.</summary>
    public DateTime? ProcessedAtUtc { get; set; }
    /// <summary>
    /// Nombre de tentatives de publication échouées. Tant qu'il est inférieur à <c>MaxPublishAttempts</c> (si configuré), le processeur réessaie.
    /// </summary>
    public int AttemptCount { get; set; }
    /// <summary>Dernier message d'erreur de publication (tronqué à 2000 caractères), ou <see langword="null"/>.</summary>
    public string? Error { get; set; }
    /// <summary>Valeur W3C <c>traceparent</c> à la mise en file du message (pour le traçage distribué à travers la publication de l'outbox).</summary>
    public string? TraceParent { get; set; }
    /// <summary>Valeur W3C <c>tracestate</c> à la mise en file du message.</summary>
    public string? TraceState { get; set; }
    /// <summary>
    /// Fin du bail (UTC) pris par un processeur sur cette ligne. Tant qu'elle est dans le futur, aucune autre instance ne la réserve ;
    /// remise à <see langword="null"/> par <c>MarkProcessedAsync</c> et <c>MarkFailedAsync</c>. <see langword="null"/> = ligne libre.
    /// </summary>
    public DateTime? LockedUntilUtc { get; set; }
    /// <summary>Identifiant de l'instance de processeur qui détient (ou a détenu en dernier) le bail ; informatif, utile à l'exploitation.</summary>
    public string? LockedBy { get; set; }
}
