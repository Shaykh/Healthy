using Healthy.Shared.Infrastructure.Messaging;
using Shouldly;

namespace Healthy.Shared.Infrastructure.Tests.Messaging;

/// <summary>Attente croissante bornée entre deux tentatives de recréation du consommateur (7.7, D18).</summary>
public sealed class ConsumerRecoveryDelayTests
{
    [Fact]
    public void Given_InitialDelay_When_ComputingNext_Then_Doubles()
    {
        RabbitMQIntegrationEventConsumerHost.NextRecoveryDelay(TimeSpan.FromSeconds(1)).ShouldBe(TimeSpan.FromSeconds(2));
        RabbitMQIntegrationEventConsumerHost.NextRecoveryDelay(TimeSpan.FromSeconds(4)).ShouldBe(TimeSpan.FromSeconds(8));
    }

    [Fact]
    public void Given_DelayNearCeiling_When_ComputingNext_Then_CappedAtThirtySeconds()
    {
        RabbitMQIntegrationEventConsumerHost.NextRecoveryDelay(TimeSpan.FromSeconds(16)).ShouldBe(TimeSpan.FromSeconds(30));
        RabbitMQIntegrationEventConsumerHost.NextRecoveryDelay(TimeSpan.FromSeconds(30)).ShouldBe(TimeSpan.FromSeconds(30));
    }
}
