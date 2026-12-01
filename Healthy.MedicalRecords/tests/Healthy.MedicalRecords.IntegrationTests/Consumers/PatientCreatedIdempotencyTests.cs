using Healthy.MedicalRecords.IntegrationTests.Infrastructure;
using Healthy.Shared.IntegrationEvents.Patient;
using Healthy.Shared.Testing.Containers;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace Healthy.MedicalRecords.IntegrationTests.Consumers;

/// <summary>
/// Tests d'intégration de l'idempotence du consommateur <c>patient.created</c> de MedicalRecords (itération 02, CT-02-003, 005 et 006).
/// Chaque test démarre l'API réelle sur une base migrée et un exchange unique, publie des messages bruts au format producteur,
/// attend l'acquittement par le consommateur (délai de 15 s), puis vérifie la base du service.
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class PatientCreatedIdempotencyTests(PostgreSqlFixture postgres, RabbitMqFixture rabbit)
{
    private const string RoutingKey = "patient.created";
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);

    /// <summary>
    /// CT-02-003 : le même événement (même <c>EventId</c>) livré deux fois avec deux <c>MessageId</c> différents ne crée qu'un dossier « Registration ».
    /// Le claim par <c>MessageId</c> ne protège pas ici : seule l'idempotence métier (D1) peut l'assurer (défauts 2.1 et 2.2).
    /// </summary>
    [Fact]
    public async Task Given_SameEventDeliveredTwiceWithDifferentMessageIds_When_Consumed_Then_SingleRegistrationRecord()
    {
        await using var scenario = await MedicalRecordsScenario.StartAsync(postgres, rabbit);
        var integrationEvent = NewEvent();

        await scenario.PublishAsync(RoutingKey, integrationEvent, Guid.NewGuid().ToString());
        await scenario.PublishAsync(RoutingKey, integrationEvent, Guid.NewGuid().ToString());
        await scenario.WaitForAcknowledgementAsync(MedicalRecordsScenario.PatientCreatedQueue, 2, Timeout);

        var records = await CountRegistrationRecordsAsync(scenario, integrationEvent.PatientId);
        records.ShouldBe(1, "one patient must have exactly one Registration record, whatever the MessageId (defects 2.1, 2.2)");
    }

    /// <summary>
    /// CT-02-005 : un échec de validation du handler (identifiant patient vide) part directement en DLQ, sans retry (D5).
    /// Vérifie que l'échec n'est plus journalisé puis acquitté silencieusement : il est définitif et part en DLQ (défaut 2.4).
    /// </summary>
    [Fact]
    public async Task Given_ValidationFailure_When_Consumed_Then_MessageGoesStraightToDlqWithoutRetry()
    {
        await using var scenario = await MedicalRecordsScenario.StartAsync(postgres, rabbit);
        var integrationEvent = NewEvent() with { PatientId = Guid.Empty };

        await scenario.PublishAsync(RoutingKey, integrationEvent, Guid.NewGuid().ToString());
        await scenario.WaitForAcknowledgementAsync(MedicalRecordsScenario.PatientCreatedQueue, 1, Timeout);

        var deadLetterDepth = await scenario.Client.GetQueueDepthAsync(MedicalRecordsScenario.DeadLetterQueue(MedicalRecordsScenario.PatientCreatedQueue));
        deadLetterDepth.ShouldBe(1u, "a validation failure is never healed by a retry: the message must be dead-lettered (defect 2.4)");
        var retryDepth = await scenario.Client.GetQueueDepthAsync($"{MedicalRecordsScenario.PatientCreatedQueue}.retry.5000ms");
        retryDepth.ShouldBe(0u, "a validation failure must not go through a retry queue (D5)");
    }

    /// <summary>
    /// CT-02-006 : le même message (même <c>MessageId</c>) livré avant puis après un redémarrage du service n'est pas retraité.
    /// Le test est discriminant (REV-02-002) : après la première livraison, le dossier est supprimé à la main, de sorte que la clé métier
    /// (D1) ne peut plus dédupliquer. Si le claim durable survit au redémarrage, la seconde livraison est acquittée sans traitement et
    /// il reste 0 dossier ; avec un magasin des messages traités en mémoire, le message serait retraité et le dossier recréé. Le test vérifie aussi que la ligne
    /// <c>ProcessedIntegrationMessages</c> est « traitée » et conservée environ 7 jours.
    /// </summary>
    [Fact]
    public async Task Given_ServiceRestartedBetweenTwoDeliveries_When_SameMessageRedelivered_Then_NotReprocessed()
    {
        await using var scenario = await MedicalRecordsScenario.StartAsync(postgres, rabbit);
        var integrationEvent = NewEvent();
        var messageId = Guid.NewGuid().ToString();

        await scenario.PublishAsync(RoutingKey, integrationEvent, messageId);
        await scenario.WaitForAcknowledgementAsync(MedicalRecordsScenario.PatientCreatedQueue, 1, Timeout);
        (await CountRegistrationRecordsAsync(scenario, integrationEvent.PatientId)).ShouldBe(1, "precondition: the first delivery creates the record");

        // La clé métier ne protège plus : seul le claim durable peut empêcher le retraitement.
        await scenario.WithDbAsync(db => db.MedicalRecords.IgnoreQueryFilters()
            .Where(record => record.PatientId == integrationEvent.PatientId && record.RecordType == "Registration").ExecuteDeleteAsync());
        (await ProcessedRowCountAsync(scenario, messageId)).ShouldBe(1,
            "the processed-message row must be marked processed and kept about 7 days (durable store)");

        await scenario.RestartServiceAsync();

        await scenario.PublishAsync(RoutingKey, integrationEvent, messageId);
        await scenario.WaitForAcknowledgementAsync(MedicalRecordsScenario.PatientCreatedQueue, 2, Timeout);

        var records = await CountRegistrationRecordsAsync(scenario, integrationEvent.PatientId);
        records.ShouldBe(0, "the durable processed-message store must survive a restart: the message must not be handled again");
    }

    /// <summary>Nombre de lignes « traitées » du message, conservées plus de 6 jours (durée « traité » de 7 jours).</summary>
    private static Task<int> ProcessedRowCountAsync(MedicalRecordsScenario scenario, string messageId) =>
        scenario.WithDbAsync(db => db.Database.SqlQuery<int>(
            $"SELECT count(*)::int AS \"Value\" FROM \"ProcessedIntegrationMessages\" WHERE \"MessageId\" = {messageId} AND \"ProcessedAtUtc\" IS NOT NULL AND \"ExpiresAtUtc\" > now() + interval '6 days'")
            .SingleAsync());

    private static PatientCreatedIntegrationEvent NewEvent() => new()
    {
        PatientId = Guid.NewGuid(),
        FirstName = "Awa",
        LastName = "Diop",
        DateOfBirth = new DateOnly(1990, 1, 1)
    };

    private static Task<int> CountRegistrationRecordsAsync(MedicalRecordsScenario scenario, Guid patientId) =>
        scenario.WithDbAsync(db => db.MedicalRecords.IgnoreQueryFilters()
            .CountAsync(record => record.PatientId == patientId && record.RecordType == "Registration"));
}
