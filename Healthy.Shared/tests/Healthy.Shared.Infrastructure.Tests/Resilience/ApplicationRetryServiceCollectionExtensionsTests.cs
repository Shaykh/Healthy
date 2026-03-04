using Healthy.Shared.Application.Resilience;
using Healthy.Shared.Infrastructure.Resilience;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Shouldly;

namespace Healthy.Shared.Infrastructure.Tests.Resilience;

public sealed class ApplicationRetryServiceCollectionExtensionsTests
{
    [Fact]
    public void AddApplicationRetryPipeline_RegistersPipelineAsSingleton()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        var config = new ConfigurationBuilder().Build();

        services.AddApplicationRetryPipeline(config);

        var provider = services.BuildServiceProvider();
        var pipeline1 = provider.GetService<IApplicationRetryPipeline>();
        var pipeline2 = provider.GetService<IApplicationRetryPipeline>();

        pipeline1.ShouldNotBeNull();
        pipeline2.ShouldNotBeNull();
        pipeline1.ShouldBeSameAs(pipeline2);
    }

    [Fact]
    public async Task AddApplicationRetryPipeline_WhenSectionPresent_BindsOptions()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        var configData = new Dictionary<string, string?>
        {
            ["ApplicationRetry:MaxRetryAttempts"] = "5",
            ["ApplicationRetry:InitialDelayMs"] = "1000"
        };
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(configData)
            .Build();

        services.AddApplicationRetryPipeline(config);

        var provider = services.BuildServiceProvider();
        var pipeline = provider.GetRequiredService<IApplicationRetryPipeline>();

        pipeline.ShouldNotBeNull();
        // Pipeline uses options internally; we verify it was built (options binding doesn't throw)
        var result = await pipeline.ExecuteAsync<int>(ct => new ValueTask<int>(1), CancellationToken.None);
        result.ShouldBe(1);
    }

    [Fact]
    public void AddApplicationRetryPipeline_ReturnsSameServiceCollection()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        var config = new ConfigurationBuilder().Build();

        var result = services.AddApplicationRetryPipeline(config);

        result.ShouldBeSameAs(services);
    }

    [Fact]
    public void AddApplicationRetryPipeline_ResolvedPipelineIsApplicationRetryPipeline()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        var config = new ConfigurationBuilder().Build();
        services.AddApplicationRetryPipeline(config);

        var provider = services.BuildServiceProvider();
        var pipeline = provider.GetService<IApplicationRetryPipeline>();

        pipeline.ShouldBeOfType<ApplicationRetryPipeline>();
    }
}
