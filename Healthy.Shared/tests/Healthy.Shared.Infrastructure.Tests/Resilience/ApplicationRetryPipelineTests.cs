using Healthy.Shared.Application.Resilience;
using Healthy.Shared.Infrastructure.Resilience;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using Shouldly;

namespace Healthy.Shared.Infrastructure.Tests.Resilience;

public sealed class ApplicationRetryPipelineTests
{
    private static IApplicationRetryPipeline CreatePipeline(
        int maxRetryAttempts = 3,
        int initialDelayMs = 1)
    {
        var options = Options.Create(new ApplicationRetryOptions
        {
            MaxRetryAttempts = maxRetryAttempts,
            InitialDelayMs = initialDelayMs
        });
        var logger = new Mock<ILogger<ApplicationRetryPipeline>>().Object;
        return new ApplicationRetryPipeline(options, logger);
    }

    [Fact]
    public async Task ExecuteAsync_WhenActionSucceeds_ReturnsValue()
    {
        var pipeline = CreatePipeline();
        var result = await pipeline.ExecuteAsync<int>(ct => new ValueTask<int>(42), CancellationToken.None);

        result.ShouldBe(42);
    }

    [Fact]
    public async Task ExecuteAsync_WhenActionThrowsTimeoutException_RetriesThenSucceeds()
    {
        var pipeline = CreatePipeline(maxRetryAttempts: 3, initialDelayMs: 1);
        var attempt = 0;

        var result = await pipeline.ExecuteAsync<int>(ct =>
        {
            attempt++;
            if (attempt < 2)
                throw new TimeoutException("Transient");
            return new ValueTask<int>(99);
        }, CancellationToken.None);

        attempt.ShouldBe(2);
        result.ShouldBe(99);
    }

    [Fact]
    public async Task ExecuteAsync_WhenActionAlwaysThrowsTimeoutException_ThrowsAfterRetriesExhausted()
    {
        var pipeline = CreatePipeline(maxRetryAttempts: 2, initialDelayMs: 1);
        var attempt = 0;

        var ex = await Should.ThrowAsync<TimeoutException>(async () =>
            await pipeline.ExecuteAsync<int>(ct =>
            {
                attempt++;
                throw new TimeoutException("Always fails");
            }, CancellationToken.None));

        ex.Message.ShouldBe("Always fails");
        attempt.ShouldBe(3); // 1 initial + 2 retries
    }

    [Fact]
    public async Task ExecuteAsync_WhenActionThrowsInvalidOperationException_DoesNotRetry()
    {
        var pipeline = CreatePipeline(maxRetryAttempts: 3, initialDelayMs: 1);
        var attempt = 0;

        var ex = await Should.ThrowAsync<InvalidOperationException>(async () =>
            await pipeline.ExecuteAsync<int>(ct =>
            {
                attempt++;
                throw new InvalidOperationException("Not transient");
            }, CancellationToken.None));

        ex.Message.ShouldBe("Not transient");
        attempt.ShouldBe(1);
    }

    [Fact]
    public async Task ExecuteAsync_WhenActionThrowsOperationCanceledException_DoesNotRetry()
    {
        var pipeline = CreatePipeline(maxRetryAttempts: 3, initialDelayMs: 1);
        var attempt = 0;

        await Should.ThrowAsync<OperationCanceledException>(async () =>
            await pipeline.ExecuteAsync<int>(ct =>
            {
                attempt++;
                throw new OperationCanceledException();
            }, CancellationToken.None));

        attempt.ShouldBe(1);
    }

    [Fact]
    public async Task ExecuteAsync_WhenActionThrowsDbUpdateExceptionWithTransientInner_RetriesThenSucceeds()
    {
        var pipeline = CreatePipeline(maxRetryAttempts: 3, initialDelayMs: 1);
        var attempt = 0;
        // PostgresException with a transient SqlState (e.g. 40001 serialization_failure) - IsTransient may be true
        var transientInner = new TimeoutException("Connection timeout");

        var result = await pipeline.ExecuteAsync<int>(ct =>
        {
            attempt++;
            if (attempt < 2)
                throw new DbUpdateException("Update failed", transientInner);
            return new ValueTask<int>(7);
        }, CancellationToken.None);

        attempt.ShouldBe(2);
        result.ShouldBe(7);
    }

    [Fact]
    public async Task ExecuteAsync_WhenActionThrowsDbUpdateExceptionWithNonTransientInner_DoesNotRetry()
    {
        var pipeline = CreatePipeline(maxRetryAttempts: 3, initialDelayMs: 1);
        var attempt = 0;
        var inner = new InvalidOperationException("Constraint violation");

        var ex = await Should.ThrowAsync<DbUpdateException>(async () =>
            await pipeline.ExecuteAsync<int>(ct =>
            {
                attempt++;
                throw new DbUpdateException("Update failed", inner);
            }, CancellationToken.None));

        attempt.ShouldBe(1);
    }

    [Fact]
    public async Task ExecuteAsync_WhenCancellationRequested_ThrowsWithoutRetry()
    {
        var pipeline = CreatePipeline(maxRetryAttempts: 3, initialDelayMs: 1);
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Should.ThrowAsync<OperationCanceledException>(async () =>
            await pipeline.ExecuteAsync<int>(ct =>
            {
                ct.ThrowIfCancellationRequested();
                throw new TimeoutException("Would retry");
            }, cts.Token));
    }

    [Fact]
    public async Task ExecuteAsync_WhenDefaultOptions_ExecutesSuccessfully()
    {
        var options = Options.Create(new ApplicationRetryOptions());
        var logger = new Mock<ILogger<ApplicationRetryPipeline>>().Object;
        var pipeline = new ApplicationRetryPipeline(options, logger);

        var result = await pipeline.ExecuteAsync<string>(ct => new ValueTask<string>("ok"), CancellationToken.None);

        result.ShouldBe("ok");
    }
}
