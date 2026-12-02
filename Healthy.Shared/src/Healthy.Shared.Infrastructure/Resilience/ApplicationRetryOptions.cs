namespace Healthy.Shared.Infrastructure.Resilience;

/// <summary>
/// Configuration de la nouvelle tentative applicative (commandes critiques).
/// </summary>
public sealed class ApplicationRetryOptions
{
    /// <summary>Nom de la section de configuration (<c>ApplicationRetry</c>).</summary>
    public const string SectionName = "ApplicationRetry";

    /// <summary>
    /// Nombre maximal de nouvelles tentatives, hors première tentative. Défaut : 3.
    /// </summary>
    public int MaxRetryAttempts { get; set; } = 3;

    /// <summary>
    /// Délai initial en millisecondes avant la première nouvelle tentative ; une temporisation croissante (backoff) exponentielle avec gigue est appliquée. Défaut : 500.
    /// </summary>
    public int InitialDelayMs { get; set; } = 500;
}
