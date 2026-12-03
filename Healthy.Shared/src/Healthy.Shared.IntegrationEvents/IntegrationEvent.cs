namespace Healthy.Shared.IntegrationEvents;

/// <summary>
/// Classe de base de tous les événements d'intégration.
/// Les événements d'intégration servent à la communication entre services, par l'intermédiaire de files de messages.
/// Porte l'enveloppe v2 (catalogue § 3.2, décision D7) : les champs ajoutés par l'itération 09 prennent une valeur par défaut à la lecture
/// d'un ancien message, et sont complétés à l'écriture par l'outbox (<c>IOutboxWriter</c>).
/// </summary>
public abstract record IntegrationEvent
{
    /// <summary>Identifiant de l'événement, généré à la construction ; stable d'une republication à l'autre par l'outbox, il sert de clé d'idempotence métier aux consommateurs sans clé naturelle.</summary>
    public Guid EventId { get; init; } = Guid.NewGuid();
    /// <summary>Date et heure (UTC) de l'événement.</summary>
    public DateTime OccurredOn { get; init; } = DateTime.UtcNow;
    /// <summary>Version du schéma de l'événement (défaut 1) ; une rupture de schéma crée une nouvelle routing key suffixée <c>.v2</c>.</summary>
    public int EventVersion { get; init; } = 1;
    /// <summary>Nom du service producteur ; complété par l'outbox (chaîne vide dans un message antérieur à l'itération 09).</summary>
    public string Producer { get; init; } = string.Empty;
    /// <summary><c>X-Correlation-ID</c> de la requête d'origine ; complété par l'outbox, <see langword="null"/> hors requête.</summary>
    public string? CorrelationId { get; init; }
    /// <summary>Établissement concerné ; repris du contexte d'établissement par l'outbox s'il n'est pas renseigné, <see langword="null"/> sinon.</summary>
    public Guid? EstablishmentId { get; init; }
    /// <summary>Classification des données, déduite de <see cref="EventClassificationAttribute"/> par l'outbox (<see cref="IntegrationEvents.DataClassification.Internal"/> dans un message antérieur à l'itération 09).</summary>
    public DataClassification DataClassification { get; init; } = DataClassification.Internal;

    /// <summary>
    /// Retourne une copie de l'événement (même type d'exécution) dont les champs de l'enveloppe sont ceux fournis.
    /// Utilisée par l'outbox pour compléter l'enveloppe d'un événement construit par un gestionnaire.
    /// </summary>
    /// <param name="producer">Nom du service producteur.</param>
    /// <param name="correlationId">Identifiant de corrélation.</param>
    /// <param name="establishmentId">Établissement concerné.</param>
    /// <param name="dataClassification">Classification des données.</param>
    public IntegrationEvent WithEnvelope(string producer, string? correlationId, Guid? establishmentId, DataClassification dataClassification) =>
        this with
        {
            Producer = producer,
            CorrelationId = correlationId,
            EstablishmentId = establishmentId,
            DataClassification = dataClassification
        };
}
