namespace Healthy.Shared.Infrastructure.Messaging;

/// <summary>
/// Options du magasin d'idempotence, liées à la section de configuration <c>ProcessedMessages</c> (D4).
/// </summary>
public sealed class ProcessedMessageOptions
{
    /// <summary>Nom de la section de configuration.</summary>
    public const string SectionName = "ProcessedMessages";

    /// <summary>Durée de vie d'un claim « en cours », en minutes. Un claim abandonné redevient vite réclamable. Défaut 5.</summary>
    public int ClaimTtlMinutes { get; set; } = 5;

    /// <summary>Durée de conservation d'un message « traité », en jours. Au-delà, la clé métier (D1) couvre le doublon. Défaut 7.</summary>
    public int ProcessedTtlDays { get; set; } = 7;

    /// <summary>Intervalle de la purge des lignes expirées, en minutes. Défaut 60.</summary>
    public int PurgeIntervalMinutes { get; set; } = 60;

    /// <summary>Durée de vie d'un claim « en cours ».</summary>
    public TimeSpan ClaimTtl => TimeSpan.FromMinutes(ClaimTtlMinutes);

    /// <summary>Durée de conservation d'un message « traité ».</summary>
    public TimeSpan ProcessedTtl => TimeSpan.FromDays(ProcessedTtlDays);

    /// <summary>Intervalle de la purge des lignes expirées.</summary>
    public TimeSpan PurgeInterval => TimeSpan.FromMinutes(PurgeIntervalMinutes);

    /// <summary>
    /// Vérifie que toutes les durées sont strictement positives.
    /// </summary>
    /// <exception cref="InvalidOperationException">Une durée est inférieure ou égale à zéro.</exception>
    public ProcessedMessageOptions Validate()
    {
        if (ClaimTtlMinutes <= 0)
            throw new InvalidOperationException("ProcessedMessages:ClaimTtlMinutes must be greater than zero.");
        if (ProcessedTtlDays <= 0)
            throw new InvalidOperationException("ProcessedMessages:ProcessedTtlDays must be greater than zero.");
        if (PurgeIntervalMinutes <= 0)
            throw new InvalidOperationException("ProcessedMessages:PurgeIntervalMinutes must be greater than zero.");
        return this;
    }
}
