namespace Healthy.Gateway.Resilience;

/// <summary>
/// Configuration du circuit breaker appliqué aux requêtes de la Gateway vers les services en aval.
/// Liée à la section de configuration « CircuitBreaker » (facultative).
/// </summary>
public sealed class CircuitBreakerOptions
{
    public const string SectionName = "CircuitBreaker";

    /// <summary>
    /// Ratio d'échecs (0,0 à 1,0) qui ouvre le circuit. Valeur par défaut : 0,5 (50 %).
    /// </summary>
    public double FailureRatio { get; set; } = 0.5;

    /// <summary>
    /// Nombre minimal de requêtes dans la fenêtre d'échantillonnage avant que le circuit puisse s'ouvrir (au moins 2). Valeur par défaut : 5.
    /// </summary>
    public int MinimumThroughput { get; set; } = 5;

    /// <summary>
    /// Durée de la fenêtre d'échantillonnage, en secondes. Valeur par défaut : 30.
    /// </summary>
    public int SamplingDurationSeconds { get; set; } = 30;

    /// <summary>
    /// Durée, en secondes, pendant laquelle le circuit reste ouvert avant de passer à l'état semi-ouvert. Valeur par défaut : 30.
    /// </summary>
    public int BreakDurationSeconds { get; set; } = 30;

    /// <summary>
    /// Délai d'attente de connexion TCP, en secondes, à l'ouverture des connexions vers les services en aval. Valeur par défaut : 10.
    /// </summary>
    public int ConnectTimeoutSeconds { get; set; } = 10;
}
