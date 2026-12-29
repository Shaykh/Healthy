using Healthy.Shared.Infrastructure.Messaging;
using Healthy.Shared.IntegrationEvents;
using Healthy.Shared.IntegrationEvents.Appointment;
using Healthy.Shared.IntegrationEvents.Payment;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

namespace Healthy.Notification.Infrastructure.Tests;

/// <summary>Contrat des événements de paiement consommés par Notification (itération 17, D12) : routing key, file, type et classification.</summary>
public sealed class PaymentConsumedEventsContractTests
{
    [Theory]
    [InlineData("payment.failed", "notification.payment.failed", typeof(PaymentFailedIntegrationEvent))]
    [InlineData("payment.refunded", "notification.payment.refunded", typeof(PaymentRefundedIntegrationEvent))]
    [InlineData("appointment.expired", "notification.appointment.expired", typeof(AppointmentExpiredIntegrationEvent))]
    public void Given_PaymentEvent_When_ReadingTheSubscriptions_Then_QueueAndTypeAreThoseOfTheCatalogue(string routingKey, string queue, Type eventType)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = "Host=localhost;Database=t;Username=t;Password=t",
            ["ConnectionStrings:RabbitMQ"] = "amqp://guest:guest@localhost:5672/",
            ["Sms:Provider"] = "Simulator"
        }).Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddInfrastructureServices(configuration);

        var subscription = services.BuildServiceProvider().GetRequiredService<IntegrationEventConsumerOptions>().Subscriptions.Single(s => s.RoutingKey == routingKey);

        subscription.QueueName.ShouldBe(queue);
        subscription.EventType.ShouldBe(eventType);
        ((EventClassificationAttribute?)Attribute.GetCustomAttribute(eventType, typeof(EventClassificationAttribute)))!.Classification.ShouldBe(DataClassification.Personal);
    }
}
