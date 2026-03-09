namespace Healthy.Gateway.Resilience;

/// <summary>
/// Configuration for the circuit breaker applied to Gateway→backend requests.
/// Binds from configuration section "CircuitBreaker" (optional).
/// </summary>
public sealed class CircuitBreakerOptions
{
    public const string SectionName = "CircuitBreaker";

    /// <summary>
    /// Failure ratio (0.0–1.0) that opens the circuit. Default 0.5 (50%).
    /// </summary>
    public double FailureRatio { get; set; } = 0.5;

    /// <summary>
    /// Minimum number of requests in the sampling window before the circuit can open (must be at least 2). Default 5.
    /// </summary>
    public int MinimumThroughput { get; set; } = 5;

    /// <summary>
    /// Sampling window duration in seconds. Default 30.
    /// </summary>
    public int SamplingDurationSeconds { get; set; } = 30;

    /// <summary>
    /// Duration in seconds the circuit stays open before attempting half-open. Default 30.
    /// </summary>
    public int BreakDurationSeconds { get; set; } = 30;

    /// <summary>
    /// TCP connect timeout in seconds when opening connections to backends. Default 10.
    /// </summary>
    public int ConnectTimeoutSeconds { get; set; } = 10;
}
