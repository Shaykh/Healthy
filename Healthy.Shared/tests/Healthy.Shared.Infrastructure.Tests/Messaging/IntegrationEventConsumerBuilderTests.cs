using Healthy.Shared.Infrastructure.Messaging;
using Healthy.Shared.IntegrationEvents.Appointment;
using Shouldly;

namespace Healthy.Shared.Infrastructure.Tests.Messaging;

public sealed class IntegrationEventConsumerBuilderTests
{
    [Fact]
    public void Build_WhenOnlySubscriptions_ReturnsDefaults()
    {
        var builder = new IntegrationEventConsumerBuilder();
        builder.AddSubscription<AppointmentCompletedIntegrationEvent>("test.queue", "appointment.completed");
        var options = builder.Build();

        options.Subscriptions.Count.ShouldBe(1);
        options.Subscriptions[0].QueueName.ShouldBe("test.queue");
        options.Subscriptions[0].RoutingKey.ShouldBe("appointment.completed");
        options.Subscriptions[0].EventType.ShouldBe(typeof(AppointmentCompletedIntegrationEvent));
        options.MaxRetryCount.ShouldBe(3);
        options.RetryDelays.ShouldBe([TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(30), TimeSpan.FromMinutes(2)]);
        options.UseDeadLetterQueue.ShouldBeTrue();
        options.DeadLetterQueueSuffix.ShouldBe(".dlq");
        options.UseIdempotency.ShouldBeTrue();
    }

    [Fact]
    public void Build_WhenWithMaxRetryCount_ReturnsConfiguredValue()
    {
        var builder = new IntegrationEventConsumerBuilder();
        builder.AddSubscription<AppointmentCompletedIntegrationEvent>("q", "rk").WithMaxRetryCount(5);
        var options = builder.Build();

        options.MaxRetryCount.ShouldBe(5);
    }

    [Fact]
    public void Build_WhenWithDeadLetterQueueFalse_ReturnsFalse()
    {
        var builder = new IntegrationEventConsumerBuilder();
        builder.AddSubscription<AppointmentCompletedIntegrationEvent>("q", "rk").WithDeadLetterQueue(false);
        var options = builder.Build();

        options.UseDeadLetterQueue.ShouldBeFalse();
    }

    [Fact]
    public void Build_WhenWithDeadLetterQueueSuffix_ReturnsConfiguredValue()
    {
        var builder = new IntegrationEventConsumerBuilder();
        builder.AddSubscription<AppointmentCompletedIntegrationEvent>("q", "rk").WithDeadLetterQueueSuffix(".dead");
        var options = builder.Build();

        options.DeadLetterQueueSuffix.ShouldBe(".dead");
    }

    [Fact]
    public void Build_WhenWithIdempotencyFalse_ReturnsFalse()
    {
        var builder = new IntegrationEventConsumerBuilder();
        builder.AddSubscription<AppointmentCompletedIntegrationEvent>("q", "rk").WithIdempotency(false);
        var options = builder.Build();

        options.UseIdempotency.ShouldBeFalse();
    }

    [Fact]
    public void Build_WhenMultipleSubscriptions_ReturnsAll()
    {
        var builder = new IntegrationEventConsumerBuilder();
        builder
            .AddSubscription<AppointmentCompletedIntegrationEvent>("q1", "rk1")
            .AddSubscription<AppointmentCancelledIntegrationEvent>("q2", "rk2");
        var options = builder.Build();

        options.Subscriptions.Count.ShouldBe(2);
        options.Subscriptions[0].QueueName.ShouldBe("q1");
        options.Subscriptions[1].QueueName.ShouldBe("q2");
    }

    [Fact]
    public void Given_RetryDelays_When_Building_Then_OptionsCarryConfiguredDelays()
    {
        var builder = new IntegrationEventConsumerBuilder();
        builder.AddSubscription<AppointmentCompletedIntegrationEvent>("q", "rk")
            .WithRetryDelays(TimeSpan.FromMilliseconds(100), TimeSpan.FromSeconds(1));
        var options = builder.Build();

        options.RetryDelays.ShouldBe([TimeSpan.FromMilliseconds(100), TimeSpan.FromSeconds(1)]);
    }

    [Fact]
    public void Given_NoDelay_When_ConfiguringRetryDelays_Then_Throws()
    {
        var builder = new IntegrationEventConsumerBuilder();

        Should.Throw<ArgumentException>(() => builder.WithRetryDelays());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1000)]
    public void Given_NonPositiveDelay_When_ConfiguringRetryDelays_Then_Throws(int milliseconds)
    {
        var builder = new IntegrationEventConsumerBuilder();

        Should.Throw<ArgumentException>(() => builder.WithRetryDelays(TimeSpan.FromSeconds(1), TimeSpan.FromMilliseconds(milliseconds)));
    }

    /// <summary>REV-01-014 : les délais par défaut sont partagés par référence ; ils ne doivent pas être modifiables.</summary>
    [Fact]
    public void Given_DefaultOptions_When_MutatingDefaultRetryDelays_Then_NotPossible()
    {
        var shared = (IList<TimeSpan>)IntegrationEventConsumerOptions.DefaultRetryDelays;

        Should.Throw<NotSupportedException>(() => shared[0] = TimeSpan.Zero);
    }

    /// <summary>REV-01-014 : <c>WithRetryDelays</c> copie les délais reçus ; modifier le tableau de l'appelant après coup n'a aucun effet.</summary>
    [Fact]
    public void Given_CallerArray_When_MutatedAfterConfiguring_Then_OptionsAreUnchanged()
    {
        var delays = new[] { TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2) };
        var builder = new IntegrationEventConsumerBuilder();
        builder.WithRetryDelays(delays);

        delays[0] = TimeSpan.Zero;

        builder.Build().RetryDelays[0].ShouldBe(TimeSpan.FromSeconds(1));
    }
}
