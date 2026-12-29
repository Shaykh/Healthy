using Healthy.Shared.Infrastructure.Messaging;
using Healthy.Shared.IntegrationEvents.Appointment;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using Shouldly;

namespace Healthy.Payment.Infrastructure.Tests;

/// <summary>Contrat des événements de rendez-vous consommés par Payment : routing key, file et type, ceux du catalogue.</summary>
public sealed class AppointmentConsumedEventsContractTests
{
    [Theory]
    [InlineData("appointment.booked", "payment.appointment.booked", typeof(AppointmentBookedIntegrationEvent))]
    [InlineData("appointment.payment-requested", "payment.appointment.payment-requested", typeof(AppointmentPaymentRequestedIntegrationEvent))]
    [InlineData("appointment.cancelled.v2", "payment.appointment.cancelled.v2", typeof(AppointmentCancelledV2IntegrationEvent))]
    [InlineData("appointment.payment-unapplied", "payment.appointment.payment-unapplied", typeof(AppointmentPaymentUnappliedIntegrationEvent))]
    public void Given_AppointmentEvent_When_ReadingTheSubscriptions_Then_QueueAndTypeAreThoseOfTheCatalogue(string routingKey, string queue, Type eventType)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Payment:Provider"] = "Simulator",
            ["Payment:Webhook:Secret"] = "test-secret"
        }).Build();
        var services = new ServiceCollection();

        services.AddInfrastructureServices(configuration, new HostingEnvironment { EnvironmentName = Environments.Development });

        var options = (IntegrationEventConsumerOptions)services.Single(d => d.ServiceType == typeof(IntegrationEventConsumerOptions)).ImplementationInstance!;
        var subscription = options.Subscriptions.Single(s => s.RoutingKey == routingKey);
        subscription.QueueName.ShouldBe(queue);
        subscription.EventType.ShouldBe(eventType);
    }
}
