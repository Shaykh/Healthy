using Healthy.Shared.Application.Resilience;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;
using Polly;
using Polly.Retry;

namespace Healthy.Shared.Infrastructure.Resilience;

/// <summary>
/// Application-level retry pipeline using Polly. Retries only on transient failures
/// (e.g. Npgsql connection/timeout, DbUpdateException with transient inner, TimeoutException).
/// </summary>
public sealed class ApplicationRetryPipeline : IApplicationRetryPipeline
{
    private readonly ResiliencePipeline _pipeline;
    private readonly ILogger<ApplicationRetryPipeline> _logger;

    public ApplicationRetryPipeline(IOptions<ApplicationRetryOptions> options, ILogger<ApplicationRetryPipeline> logger)
    {
        _logger = logger;
        var opts = options?.Value ?? new ApplicationRetryOptions();
        _pipeline = new ResiliencePipelineBuilder()
            .AddRetry(new RetryStrategyOptions
            {
                MaxRetryAttempts = opts.MaxRetryAttempts,
                Delay = TimeSpan.FromMilliseconds(opts.InitialDelayMs),
                BackoffType = DelayBackoffType.Exponential,
                UseJitter = true,
                ShouldHandle = new PredicateBuilder().Handle<Exception>(IsTransient),
                OnRetry = args =>
                {
                    _logger.LogWarning(args.Outcome.Exception,
                        "Application retry attempt {Attempt} for critical operation after transient failure",
                        args.AttemptNumber);
                    return ValueTask.CompletedTask;
                }
            })
            .Build();
    }

    public async ValueTask<T> ExecuteAsync<T>(Func<CancellationToken, ValueTask<T>> action, CancellationToken cancellationToken)
    {
        return await _pipeline.ExecuteAsync(async ct =>
        {
            var result = await action(ct);
            return result;
        }, cancellationToken);
    }

    private static bool IsTransient(Exception ex)
    {
        if (ex is OperationCanceledException)
            return false;

        if (ex is TimeoutException)
            return true;

        if (ex is NpgsqlException npgsql)
            return npgsql.IsTransient;

        if (ex is DbUpdateException dbEx && dbEx.InnerException is { } inner)
            return IsTransient(inner);

        return false;
    }
}
