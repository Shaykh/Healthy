using Healthy.Directory.Domain;
using Healthy.Directory.IntegrationTests.Infrastructure;
using Healthy.Shared.IntegrationEvents.Compliance;
using Healthy.Shared.IntegrationEvents.Staff;
using Healthy.Shared.Testing;
using Healthy.Shared.Testing.Containers;
using Healthy.Shared.Testing.Messaging;
using Shouldly;

namespace Healthy.Directory.IntegrationTests.Api;

/// <summary>
/// Abonnements réels de Directory au courtier : <c>compliance.verification-document-added</c> alimente les justificatifs d'un établissement, et
/// <c>staff.membership-changed</c> avec <c>staff.professional-verified</c> publient un établissement vérifié (RG-013), puis <c>staff.professional-verification-withdrawn</c> le ramène à vérifié. L'exchange est propre au test ; les files du service
/// ont des noms fixes, nettoyés avant le démarrage.
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class ConsumerRoundTripTests(PostGisFixture postgis, RabbitMqFixture rabbit)
{
    private static readonly string[] Queues =
    [
        "directory.staff.membership-changed",
        "directory.staff.professional-verified",
        "directory.staff.professional-suspended",
        "directory.staff.professional-verification-withdrawn",
        "directory.compliance.verification-document-added"
    ];

    /// <summary>Arguments de file de l'hôte consommateur (DLX partagé) : une file pré-déclarée doit être équivalente à celle que l'hôte déclare.</summary>
    private static Dictionary<string, object?> ConsumerQueueArguments(string queue) => new()
    {
        ["x-dead-letter-exchange"] = "healthy.dlx",
        ["x-dead-letter-routing-key"] = queue + ".dlq"
    };

    [Fact]
    public async Task Given_EventsOnTheBroker_When_TheServiceConsumes_Then_TheDocumentIsStoredAndTheEstablishmentIsPublished()
    {
        var database = await DirectoryDatabase.CreateAsync(postgis);
        var seeded = await database.SeedEstablishmentAsync("Clinique", pending: true);
        var names = MessagingTestNames.Create();
        await using var client = await RabbitMqTestClient.ConnectAsync(rabbit.ConnectionString);
        await client.CleanupAsync(names.Exchange, Queues);
        await client.DeclareBoundQueueAsync(names.Exchange, "directory.compliance.verification-document-added", "compliance.verification-document-added", ConsumerQueueArguments("directory.compliance.verification-document-added"));
        await client.DeclareBoundQueueAsync(names.Exchange, "directory.staff.membership-changed", "staff.membership-changed", ConsumerQueueArguments("directory.staff.membership-changed"));
        await client.DeclareBoundQueueAsync(names.Exchange, "directory.staff.professional-verified", "staff.professional-verified", ConsumerQueueArguments("directory.staff.professional-verified"));
        await client.DeclareBoundQueueAsync(names.Exchange, "directory.staff.professional-verification-withdrawn", "staff.professional-verification-withdrawn", ConsumerQueueArguments("directory.staff.professional-verification-withdrawn"));

        await using var factory = new DirectoryApiFactory(database, rabbit.ConnectionString, names.Exchange);
        using var http = factory.CreateClient();

        // Le service vérifie l'établissement via l'API ; les événements arrivent ensuite du courtier.
        var verified = await http.SendAsAsync(TestIdentity.Verifier, HttpMethod.Post, $"/api/v1/establishments/{seeded.EstablishmentId}/verify");
        verified.IsSuccessStatusCode.ShouldBeTrue(await verified.Content.ReadAsStringAsync());

        var documentId = Guid.NewGuid();
        await client.PublishRawAsync(names.Exchange, "compliance.verification-document-added", IntegrationEventPayload.Serialize(
            new VerificationDocumentAddedIntegrationEvent { DocumentId = documentId, SubjectKind = "establishment", SubjectId = seeded.EstablishmentId, Kind = "establishment_authorisation" }),
            messageId: Guid.NewGuid().ToString());

        var professionalId = Guid.NewGuid();
        await client.PublishRawAsync(names.Exchange, "staff.professional-verified", IntegrationEventPayload.Serialize(
            new ProfessionalVerifiedIntegrationEvent { ProfessionalId = professionalId }), messageId: Guid.NewGuid().ToString());
        await client.PublishRawAsync(names.Exchange, "staff.membership-changed", IntegrationEventPayload.Serialize(
            new MembershipChangedIntegrationEvent { MembershipId = Guid.NewGuid(), ProfessionalId = professionalId, Roles = ["practitioner"], Status = "active", EstablishmentId = seeded.EstablishmentId }),
            messageId: Guid.NewGuid().ToString());

        long documents = 0, published = 0, practitioners = 0;
        try
        {
            await Eventually.AssertAsync(async () =>
            {
                await using var connection = await DirectoryDatabase.OpenAsync(database.AdminConnectionString);
                documents = await DirectoryDatabase.ScalarAsync(connection, "SELECT count(*) FROM \"EstablishmentDocuments\" WHERE \"Id\" = @id", ("id", documentId));
                published = await DirectoryDatabase.ScalarAsync(connection, "SELECT count(*) FROM \"Establishments\" WHERE \"Id\" = @id AND \"Status\" = 'published'", ("id", seeded.EstablishmentId));
                practitioners = await DirectoryDatabase.ScalarAsync(connection, "SELECT count(*) FROM \"EstablishmentPractitioners\" WHERE \"EstablishmentId\" = @id", ("id", seeded.EstablishmentId));
                return documents == 1 && published == 1;
            }, TimeSpan.FromSeconds(30));
        }
        catch (TimeoutException exception)
        {
            throw new TimeoutException($"documents={documents}, published={published}, practitioners={practitioners}", exception);
        }

        // Décision du point d'arrêt 3 : le retrait de la vérification fait repasser l'établissement de published à verified (plus de praticien vérifié).
        await client.PublishRawAsync(names.Exchange, "staff.professional-verification-withdrawn", IntegrationEventPayload.Serialize(
            new ProfessionalVerificationWithdrawnIntegrationEvent { ProfessionalId = professionalId }), messageId: Guid.NewGuid().ToString());
        await Eventually.AssertAsync(async () =>
        {
            await using var connection = await DirectoryDatabase.OpenAsync(database.AdminConnectionString);
            return await DirectoryDatabase.ScalarAsync(connection, "SELECT count(*) FROM \"Establishments\" WHERE \"Id\" = @id AND \"Status\" = 'verified'", ("id", seeded.EstablishmentId)) == 1;
        }, TimeSpan.FromSeconds(30));

        await client.CleanupAsync(names.Exchange, Queues);
    }
}
