using Healthy.Notification.Infrastructure;
using Healthy.Shared.Infrastructure.Messaging;
using Healthy.Shared.IntegrationEvents;
using Healthy.Shared.IntegrationEvents.Patient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

namespace Healthy.Notification.Infrastructure.Tests.Sms;

/// <summary>
/// Contrat des événements consommés par Notification pour les SMS (CT-13-020 et CT-13-022, catalogue § 6.2 et règle 6.3) : routing key, file, type et classification
/// <c>personal</c> de chacun des quatre événements ; <c>patient.deletion-cancelled</c> et <c>patient.profile-updated</c> ne sont pas consommés (aucun SMS d'annulation ni de bienvenue).
/// </summary>
public sealed class SmsConsumedEventsContractTests
{
    private static IReadOnlyList<SubscriptionRegistration> Subscriptions()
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
        return services.BuildServiceProvider().GetRequiredService<IntegrationEventConsumerOptions>().Subscriptions;
    }

    public static TheoryData<string, string, Type> Expected => new()
    {
        { "patient.registered", "notification.patient.registered", typeof(PatientRegisteredIntegrationEvent) },
        { "patient.phone-changed", "notification.patient.phone-changed", typeof(PatientPhoneChangedIntegrationEvent) },
        { "patient.deletion-requested", "notification.patient.deletion-requested", typeof(PatientDeletionRequestedIntegrationEvent) },
        { "patient.account-deleted", "notification.patient.account-deleted", typeof(PatientAccountDeletedIntegrationEvent) }
    };

    [Theory]
    [MemberData(nameof(Expected))]
    public void Given_SmsEvent_When_ReadingTheSubscriptions_Then_QueueAndTypeAreThoseOfTheCatalogue(string routingKey, string queue, Type eventType)
    {
        var subscription = Subscriptions().Single(s => s.RoutingKey == routingKey);

        subscription.QueueName.ShouldBe(queue);
        subscription.EventType.ShouldBe(eventType);
        ((EventClassificationAttribute?)Attribute.GetCustomAttribute(eventType, typeof(EventClassificationAttribute)))!.Classification.ShouldBe(DataClassification.Personal);
    }

    [Fact]
    public void Given_Subscriptions_When_Listing_Then_NoNotificationSubscriptionOnCancellationOrProfileUpdate() =>
        Subscriptions().Select(s => s.RoutingKey).ShouldNotContain(k => k == "patient.deletion-cancelled" || k == "patient.profile-updated");

    [Fact]
    public void Given_PhoneEvents_When_ReadingTheirFields_Then_PhoneNumbersAppearInTheRegisteredAndChangedEventsOnly()
    {
        string[] phoneFields = ["Phone", "OldPhone", "NewPhone"];
        var carriers = typeof(PatientRegisteredIntegrationEvent).Assembly.GetTypes()
            .Where(t => t.Namespace == "Healthy.Shared.IntegrationEvents.Patient" && typeof(IntegrationEvent).IsAssignableFrom(t))
            .Where(t => t.GetProperties().Any(p => phoneFields.Contains(p.Name)))
            .Select(t => t.Name);

        carriers.ShouldBe([nameof(PatientRegisteredIntegrationEvent), nameof(PatientPhoneChangedIntegrationEvent)], ignoreOrder: true);
    }
}
