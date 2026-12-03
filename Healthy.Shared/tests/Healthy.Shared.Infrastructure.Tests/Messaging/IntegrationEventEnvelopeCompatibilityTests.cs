using System.Text.Json;
using Healthy.Shared.IntegrationEvents;
using Healthy.Shared.IntegrationEvents.Patient;
using Shouldly;

namespace Healthy.Shared.Infrastructure.Tests.Messaging;

/// <summary>
/// Compatibilité de l'enveloppe v2 (D7, CT-09-008) : les consommateurs lisent avec <c>IntegrationEventJson.Options</c> (chemin du
/// consommateur RabbitMQ) un ancien message, sans les champs v2, comme un message v2.
/// </summary>
public sealed class IntegrationEventEnvelopeCompatibilityTests
{
    public static IEnumerable<object[]> EventTypes() =>
        typeof(IntegrationEvent).Assembly.GetTypes()
            .Where(t => !t.IsAbstract && typeof(IntegrationEvent).IsAssignableFrom(t))
            .Select(t => new object[] { t });

    [Theory]
    [MemberData(nameof(EventTypes))]
    public void Given_LegacyMessageWithoutV2Fields_When_Deserialized_Then_DefaultsApply(Type eventType)
    {
        var eventId = Guid.NewGuid();
        var json = $$"""{"eventId":"{{eventId}}","occurredOn":"2026-01-02T03:04:05Z"}""";

        var evt = (IntegrationEvent)JsonSerializer.Deserialize(json, eventType, IntegrationEventJson.Options)!;

        evt.EventId.ShouldBe(eventId);
        evt.EventVersion.ShouldBe(1);
        evt.Producer.ShouldBeEmpty();
        evt.CorrelationId.ShouldBeNull();
        evt.EstablishmentId.ShouldBeNull();
        evt.DataClassification.ShouldBe(DataClassification.Internal);
    }

    [Fact]
    public void Given_LegacyPatientCreatedMessage_When_Deserialized_Then_BusinessFieldsAreRead()
    {
        var patientId = Guid.NewGuid();
        var json = $$"""{"patientId":"{{patientId}}","firstName":"Ada","lastName":"Lovelace","dateOfBirth":"1990-01-01","email":"ada@example.com","phoneNumber":"0102030405","eventId":"{{Guid.NewGuid()}}","occurredOn":"2026-01-02T03:04:05Z"}""";

        var evt = JsonSerializer.Deserialize<PatientCreatedIntegrationEvent>(json, IntegrationEventJson.Options)!;

        evt.PatientId.ShouldBe(patientId);
        evt.FirstName.ShouldBe("Ada");
        evt.EventVersion.ShouldBe(1);
    }

    [Fact]
    public void Given_V2MessageWithUnknownField_When_Deserialized_Then_EnvelopeIsReadAndUnknownFieldIgnored()
    {
        var establishment = Guid.NewGuid();
        var json = $$"""{"patientId":"{{Guid.NewGuid()}}","firstName":"Ada","lastName":"L","dateOfBirth":"1990-01-01","eventId":"{{Guid.NewGuid()}}","occurredOn":"2026-01-02T03:04:05Z","eventVersion":2,"producer":"Patient","correlationId":"c-1","establishmentId":"{{establishment}}","dataClassification":"personal","futureField":42}""";

        var evt = JsonSerializer.Deserialize<PatientCreatedIntegrationEvent>(json, IntegrationEventJson.Options)!;

        evt.EventVersion.ShouldBe(2);
        evt.Producer.ShouldBe("Patient");
        evt.CorrelationId.ShouldBe("c-1");
        evt.EstablishmentId.ShouldBe(establishment);
        evt.DataClassification.ShouldBe(DataClassification.Personal);
    }

    [Theory]
    [InlineData(DataClassification.Public, "public")]
    [InlineData(DataClassification.Internal, "internal")]
    [InlineData(DataClassification.Personal, "personal")]
    [InlineData(DataClassification.Health, "health")]
    public void Given_Classification_When_Serialized_Then_ItIsALowerCaseString(DataClassification classification, string expected)
    {
        var json = JsonSerializer.Serialize(new PatientCreatedIntegrationEvent { DataClassification = classification }, IntegrationEventJson.Options);

        JsonSerializer.Deserialize<JsonElement>(json).GetProperty("dataClassification").GetString().ShouldBe(expected);
    }
}
