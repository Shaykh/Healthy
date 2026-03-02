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
}
