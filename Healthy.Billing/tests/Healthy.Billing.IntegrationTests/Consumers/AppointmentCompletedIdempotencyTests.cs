using Healthy.Billing.IntegrationTests.Infrastructure;
using Healthy.Shared.IntegrationEvents.Appointment;
using Healthy.Shared.Testing.Containers;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace Healthy.Billing.IntegrationTests.Consumers;

/// <summary>
/// Tests d'intégration de l'idempotence du consommateur <c>appointment.completed</c> de Billing (itération 02, CT-02-001, 002, 005 et 006).
/// Chaque test démarre l'API réelle sur une base migrée et un exchange unique, publie des messages bruts au format producteur,
/// attend l'acquittement par le consommateur (délai de 15 s), puis vérifie la base du service.
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class AppointmentCompletedIdempotencyTests(PostgreSqlFixture postgres, RabbitMqFixture rabbit)
{
    private const string RoutingKey = "appointment.completed";
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);

    /// <summary>
    /// CT-02-001 : le même événement (même <c>EventId</c>) livré deux fois avec deux <c>MessageId</c> différents ne crée qu'une facture.
    /// Le claim par <c>MessageId</c> ne protège pas ici : seule l'idempotence métier (D1, D6) peut l'assurer.
    /// </summary>
    [Fact]
    public async Task Given_SameEventDeliveredTwiceWithDifferentMessageIds_When_Consumed_Then_SingleInvoice()
    {
        await using var scenario = await BillingScenario.StartAsync(postgres, rabbit);
        var integrationEvent = NewEvent();

        await scenario.PublishAsync(RoutingKey, integrationEvent, Guid.NewGuid().ToString());
        await scenario.PublishAsync(RoutingKey, integrationEvent, Guid.NewGuid().ToString());
        await scenario.WaitForAcknowledgementAsync(BillingScenario.AppointmentCompletedQueue, 2, Timeout);

        var invoices = await CountInvoicesAsync(scenario, integrationEvent.AppointmentId);
        invoices.ShouldBe(1, "one completed appointment must produce exactly one invoice, whatever the MessageId");
    }

    /// <summary>
    /// CT-02-002 : une facture déjà émise (statut Issued) puis un événement rejoué (nouveau <c>MessageId</c>) ne doit pas créer de nouveau brouillon.
    /// Vérifie que l'unicité porte sur tous les statuts de facture, et plus seulement sur les brouillons (défaut 2.3, D6).
    /// </summary>
    [Fact]
    public async Task Given_InvoiceAlreadyIssued_When_EventReplayed_Then_NoNewDraft()
    {
        await using var scenario = await BillingScenario.StartAsync(postgres, rabbit);
        var integrationEvent = NewEvent();

        await scenario.PublishAsync(RoutingKey, integrationEvent, Guid.NewGuid().ToString());
        await scenario.WaitForAcknowledgementAsync(BillingScenario.AppointmentCompletedQueue, 1, Timeout);
        (await CountInvoicesAsync(scenario, integrationEvent.AppointmentId)).ShouldBe(1, "precondition: the first delivery creates the draft");

        // La facture est émise (Draft = 0, Issued = 1) : le brouillon n'existe plus pour l'unicité actuelle.
        await scenario.WithDbAsync(db => db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE \"Invoices\" SET \"Status\" = 1 WHERE \"AppointmentId\" = {integrationEvent.AppointmentId}"));

        await scenario.PublishAsync(RoutingKey, integrationEvent, Guid.NewGuid().ToString());
        await scenario.WaitForAcknowledgementAsync(BillingScenario.AppointmentCompletedQueue, 2, Timeout);

        var invoices = await CountInvoicesAsync(scenario, integrationEvent.AppointmentId);
        invoices.ShouldBe(1, "a replayed event must not create a second invoice once the first one was issued (defect 2.3)");
    }

    /// <summary>
    /// CT-02-005 : un échec de validation du handler (identifiant patient vide) part directement en DLQ, sans retry (D5).
    /// Vérifie que l'échec n'est plus journalisé puis acquitté silencieusement : il est définitif et part en DLQ (défaut 2.4).
    /// </summary>
    [Fact]
    public async Task Given_ValidationFailure_When_Consumed_Then_MessageGoesStraightToDlqWithoutRetry()
    {
        await using var scenario = await BillingScenario.StartAsync(postgres, rabbit);
        var integrationEvent = NewEvent() with { PatientId = Guid.Empty };

        await scenario.PublishAsync(RoutingKey, integrationEvent, Guid.NewGuid().ToString());
        await scenario.WaitForAcknowledgementAsync(BillingScenario.AppointmentCompletedQueue, 1, Timeout);

        var deadLetterDepth = await scenario.Client.GetQueueDepthAsync(BillingScenario.DeadLetterQueue(BillingScenario.AppointmentCompletedQueue));
        deadLetterDepth.ShouldBe(1u, "a validation failure is never healed by a retry: the message must be dead-lettered (defect 2.4)");
        var retryDepth = await scenario.Client.GetQueueDepthAsync($"{BillingScenario.AppointmentCompletedQueue}.retry.5000ms");
        retryDepth.ShouldBe(0u, "a validation failure must not go through a retry queue (D5)");
        (await CountInvoicesAsync(scenario, integrationEvent.AppointmentId)).ShouldBe(0);
    }

    /// <summary>
    /// CT-02-006 : le même message (même <c>MessageId</c>) livré avant puis après un redémarrage du service n'est pas retraité.
    /// Le test est discriminant (REV-02-002) : après la première livraison, la facture est supprimée à la main, de sorte que la clé métier
    /// (D1, D6) ne peut plus dédupliquer. Si le claim durable survit au redémarrage, la seconde livraison est acquittée sans traitement et
    /// il reste 0 facture ; avec un magasin des messages traités en mémoire, le message serait retraité et la facture recréée. Le test vérifie aussi que la ligne
    /// <c>ProcessedIntegrationMessages</c> est « traitée » et conservée environ 7 jours.
    /// </summary>
    [Fact]
    public async Task Given_ServiceRestartedBetweenTwoDeliveries_When_SameMessageRedelivered_Then_NotReprocessed()
    {
        await using var scenario = await BillingScenario.StartAsync(postgres, rabbit);
        var integrationEvent = NewEvent();
        var messageId = Guid.NewGuid().ToString();

        await scenario.PublishAsync(RoutingKey, integrationEvent, messageId);
        await scenario.WaitForAcknowledgementAsync(BillingScenario.AppointmentCompletedQueue, 1, Timeout);
        (await CountInvoicesAsync(scenario, integrationEvent.AppointmentId)).ShouldBe(1, "precondition: the first delivery creates the invoice");

        // La clé métier ne protège plus : seul le claim durable peut empêcher le retraitement.
        await scenario.WithDbAsync(db => db.Invoices.IgnoreQueryFilters().Where(invoice => invoice.AppointmentId == integrationEvent.AppointmentId).ExecuteDeleteAsync());
        (await ProcessedRowCountAsync(scenario, messageId)).ShouldBe(1,
            "the processed-message row must be marked processed and kept about 7 days (durable store)");

        await scenario.RestartServiceAsync();

        await scenario.PublishAsync(RoutingKey, integrationEvent, messageId);
        await scenario.WaitForAcknowledgementAsync(BillingScenario.AppointmentCompletedQueue, 2, Timeout);

        var invoices = await CountInvoicesAsync(scenario, integrationEvent.AppointmentId);
        invoices.ShouldBe(0, "the durable processed-message store must survive a restart: the message must not be handled again");
    }

    /// <summary>7.5, AN-03 : le brouillon automatique est créé en XOF avec le montant par défaut (0), plus en USD.</summary>
    [Fact]
    public async Task Given_AppointmentCompleted_When_Consumed_Then_DraftIsInXofWithDefaultAmount()
    {
        await using var scenario = await BillingScenario.StartAsync(postgres, rabbit);
        var integrationEvent = NewEvent();

        await scenario.PublishAsync(RoutingKey, integrationEvent, Guid.NewGuid().ToString());
        await scenario.WaitForAcknowledgementAsync(BillingScenario.AppointmentCompletedQueue, 1, Timeout);

        var draft = await scenario.WithDbAsync(db => db.Invoices.IgnoreQueryFilters().SingleAsync(invoice => invoice.AppointmentId == integrationEvent.AppointmentId));
        draft.Currency.ShouldBe("XOF");
        draft.Amount.ShouldBe(0m);
    }

    /// <summary>Nombre de lignes « traitées » du message, conservées plus de 6 jours (durée « traité » de 7 jours).</summary>
    private static Task<int> ProcessedRowCountAsync(BillingScenario scenario, string messageId) =>
        scenario.WithDbAsync(db => db.Database.SqlQuery<int>(
            $"SELECT count(*)::int AS \"Value\" FROM \"ProcessedIntegrationMessages\" WHERE \"MessageId\" = {messageId} AND \"ProcessedAtUtc\" IS NOT NULL AND \"ExpiresAtUtc\" > now() + interval '6 days'")
            .SingleAsync());

    private static AppointmentCompletedIntegrationEvent NewEvent() => new()
    {
        AppointmentId = Guid.NewGuid(),
        PatientId = Guid.NewGuid()
    };

    private static Task<int> CountInvoicesAsync(BillingScenario scenario, Guid appointmentId) =>
        scenario.WithDbAsync(db => db.Invoices.IgnoreQueryFilters().CountAsync(invoice => invoice.AppointmentId == appointmentId));
}
