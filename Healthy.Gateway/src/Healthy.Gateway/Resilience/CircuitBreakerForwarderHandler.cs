using System.Net;
using Microsoft.Extensions.Options;
using Polly;
using Polly.CircuitBreaker;

namespace Healthy.Gateway.Resilience;

/// <summary>
/// <c>DelegatingHandler</c> qui applique un circuit breaker Polly aux requêtes sortantes vers les services en aval.
/// Lorsque le circuit est ouvert, il renvoie 503 Service Unavailable afin que la Gateway échoue rapidement.
/// </summary>
public sealed class CircuitBreakerForwarderHandler : DelegatingHandler
{
    private readonly ResiliencePipeline<HttpResponseMessage> _pipeline;
    private readonly ILogger<CircuitBreakerForwarderHandler> _logger;

    public CircuitBreakerForwarderHandler(
        IOptions<CircuitBreakerOptions> options,
        ILogger<CircuitBreakerForwarderHandler> logger)
    {
        _logger = logger;
        var opts = SanitizeOptions(options?.Value ?? new CircuitBreakerOptions());
        _pipeline = new ResiliencePipelineBuilder<HttpResponseMessage>()
            .AddCircuitBreaker(new CircuitBreakerStrategyOptions<HttpResponseMessage>
            {
                FailureRatio = opts.FailureRatio,
                MinimumThroughput = opts.MinimumThroughput,
                SamplingDuration = TimeSpan.FromSeconds(opts.SamplingDurationSeconds),
                BreakDuration = TimeSpan.FromSeconds(opts.BreakDurationSeconds),
                // Only connection failures and 5xx open the circuit; not client cancellation (TaskCanceledException).
                ShouldHandle = new PredicateBuilder<HttpResponseMessage>()
                    .Handle<HttpRequestException>()
                    .HandleResult(r => r != null && (int)r.StatusCode >= 500),
                OnOpened = args =>
                {
                    if (args.Outcome.Exception is { } ex)
                        _logger.LogWarning(ex, "Circuit breaker opened for backend after failure ratio {FailureRatio} exceeded", opts.FailureRatio);
                    else
                        _logger.LogWarning("Circuit breaker opened for backend after failure ratio {FailureRatio} exceeded (e.g. 5xx responses)", opts.FailureRatio);
                    return ValueTask.CompletedTask;
                },
                OnClosed = _ =>
                {
                    _logger.LogInformation("Circuit breaker closed for backend");
                    return ValueTask.CompletedTask;
                },
                OnHalfOpened = _ =>
                {
                    _logger.LogInformation("Circuit breaker half-open, probing backend");
                    return ValueTask.CompletedTask;
                }
            })
            .Build();
    }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        try
        {
            return await _pipeline.ExecuteAsync(
                async ct => await base.SendAsync(request, ct),
                cancellationToken);
        }
        catch (BrokenCircuitException ex)
        {
            _logger.LogWarning(ex, "Circuit is open; rejecting request to {RequestUri}", request.RequestUri);
            return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
            {
                ReasonPhrase = "Circuit breaker open; backend unavailable"
            };
        }
    }

    private static CircuitBreakerOptions SanitizeOptions(CircuitBreakerOptions opts)
    {
        return new CircuitBreakerOptions
        {
            FailureRatio = Math.Clamp(opts.FailureRatio, 0.01, 1.0),
            MinimumThroughput = Math.Max(2, opts.MinimumThroughput),
            SamplingDurationSeconds = Math.Max(1, opts.SamplingDurationSeconds),
            BreakDurationSeconds = Math.Max(1, opts.BreakDurationSeconds)
        };
    }
}
