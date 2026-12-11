using Healthy.Shared.IntegrationEvents.Compliance;
using Healthy.Shared.IntegrationEvents.Directory;
using Healthy.Shared.IntegrationEvents.Staff;
using Healthy.Shared.Testing;
using Healthy.Shared.Testing.Containers;
using Healthy.Shared.Testing.Messaging;
using Healthy.Staff.Domain;
using Healthy.Staff.IntegrationTests.Infrastructure;
using Shouldly;

namespace Healthy.Staff.IntegrationTests.Api;

/// <summary>
/// Abonnements réels de Staff au courtier : création d'établissement (RG-016), référentiels (D15), justificatifs (RG-010) et octroi de <c>practitioner</c> à la vérification (RG-011).
/// L'exchange est propre au test ; les files du service ont des noms fixes, nettoyés avant le démarrage.
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class ConsumerRoundTripTests(PostgreSqlFixture postgres, RabbitMqFixture rabbit)
{
    private static readonly string[] Queues =
    [
        "staff.directory.establishment-created",
        "staff.directory.referential-changed",
        "staff.compliance.verification-document-added",
        "staff.practitioner-grant",
        "staff.identity-sync.professional-registered",
        "staff.identity-sync.membership-changed"
    ];

    /// <summary>Arguments de file de l'hôte consommateur (DLX partagé) : une file pré-déclarée doit être équivalente à celle que l'hôte déclare.</summary>
    private static Dictionary<string, object?> ConsumerQueueArguments(string queue) => new()
    {
        ["x-dead-letter-exchange"] = "healthy.dlx",
        ["x-dead-letter-routing-key"] = queue + ".dlq"
    };

    [Fact]
    public async Task Given_EventsOnTheBroker_When_StaffConsumes_Then_TheCreatorBecomesAdminThenPractitionerAtVerification()
    {
        var database = await StaffDatabase.CreateAsync(postgres);
        var names = MessagingTestNames.Create();
        await using var client = await RabbitMqTestClient.ConnectAsync(rabbit.ConnectionString);
        await client.CleanupAsync(names.Exchange, Queues);
        await client.DeclareBoundQueueAsync(names.Exchange, "staff.directory.establishment-created", "directory.establishment-created", ConsumerQueueArguments("staff.directory.establishment-created"));
        await client.DeclareBoundQueueAsync(names.Exchange, "staff.directory.referential-changed", "directory.referential-changed", ConsumerQueueArguments("staff.directory.referential-changed"));
        await client.DeclareBoundQueueAsync(names.Exchange, "staff.compliance.verification-document-added", "compliance.verification-document-added", ConsumerQueueArguments("staff.compliance.verification-document-added"));
        await client.DeclareBoundQueueAsync(names.Exchange, "staff.practitioner-grant", "staff.professional-verified", ConsumerQueueArguments("staff.practitioner-grant"));

        await using var factory = new PlatformStaffApiFactory(database, rabbit.ConnectionString, names.Exchange);
        using var http = factory.CreateClient();

        // Un professionnel non vérifié crée un cabinet : il devient administrateur et le rôle practitioner lui est promis.
        var professionalId = await CreateDraftProfessionalAsync(database, "kc-creator");
        var establishmentId = Guid.NewGuid();
        await client.PublishRawAsync(names.Exchange, "directory.establishment-created", IntegrationEventPayload.Serialize(
            new EstablishmentCreatedIntegrationEvent { EstablishmentId = establishmentId, Kind = "practice", CreatedByKeycloakUserId = "kc-creator" }), messageId: Guid.NewGuid().ToString());

        // Un justificatif est projeté, un référentiel est mis à jour.
        var documentId = Guid.NewGuid();
        await client.PublishRawAsync(names.Exchange, "compliance.verification-document-added", IntegrationEventPayload.Serialize(
            new VerificationDocumentAddedIntegrationEvent { DocumentId = documentId, SubjectKind = "professional", SubjectId = professionalId, Kind = "diploma" }), messageId: Guid.NewGuid().ToString());
        await client.PublishRawAsync(names.Exchange, "directory.referential-changed", IntegrationEventPayload.Serialize(
            new ReferentialChangedIntegrationEvent { Kind = "specialties", Code = "nouvelle-specialite", Label = "Nouvelle", Active = true }), messageId: Guid.NewGuid().ToString());

        long memberships = 0, documents = 0, referentials = 0;
        await Eventually.AssertAsync(async () =>
        {
            await using var connection = await StaffDatabase.OpenAsync(database.AdminConnectionString);
            memberships = await StaffDatabase.ScalarAsync(connection, "SELECT count(*) FROM \"Memberships\" WHERE \"EstablishmentId\" = @id AND \"PendingPractitionerGrant\"", ("id", establishmentId));
            documents = await StaffDatabase.ScalarAsync(connection, "SELECT count(*) FROM \"ProfessionalDocuments\" WHERE \"Id\" = @id", ("id", documentId));
            referentials = await StaffDatabase.ScalarAsync(connection, "SELECT count(*) FROM \"ReferentialProjections\" WHERE \"Code\" = 'nouvelle-specialite'");
            return memberships == 1 && documents == 1 && referentials == 1;
        }, TimeSpan.FromSeconds(30));

        // Le même événement rejoué n'écrit rien de plus (idempotence).
        await client.PublishRawAsync(names.Exchange, "directory.establishment-created", IntegrationEventPayload.Serialize(
            new EstablishmentCreatedIntegrationEvent { EstablishmentId = establishmentId, Kind = "practice", CreatedByKeycloakUserId = "kc-creator" }), messageId: Guid.NewGuid().ToString());

        // La vérification (événement publié par Staff lui-même) octroie practitioner sous le contexte de chaque établissement.
        await client.PublishRawAsync(names.Exchange, "staff.professional-verified", IntegrationEventPayload.Serialize(
            new ProfessionalVerifiedIntegrationEvent { ProfessionalId = professionalId, Profession = "medecin" }), messageId: Guid.NewGuid().ToString());

        long practitioners = 0, total = 0;
        await Eventually.AssertAsync(async () =>
        {
            await using var connection = await StaffDatabase.OpenAsync(database.AdminConnectionString);
            practitioners = await StaffDatabase.ScalarAsync(connection, "SELECT count(*) FROM \"Memberships\" WHERE \"EstablishmentId\" = @id AND \"Roles\"::text LIKE '%practitioner%' AND NOT \"PendingPractitionerGrant\"", ("id", establishmentId));
            total = await StaffDatabase.ScalarAsync(connection, "SELECT count(*) FROM \"Memberships\" WHERE \"EstablishmentId\" = @id", ("id", establishmentId));
            return practitioners == 1 && total == 1;
        }, TimeSpan.FromSeconds(30));

        await client.CleanupAsync(names.Exchange, Queues);
    }

    private static async Task<Guid> CreateDraftProfessionalAsync(StaffDatabase database, string keycloakUserId)
    {
        var professional = Professional.CreateShell(keycloakUserId, "creator@example.org");
        var accessor = new Healthy.Shared.Infrastructure.Establishments.EstablishmentContext();
        await using var context = database.NewAppContext(accessor);
        context.Professionals.Add(professional);
        await context.SaveChangesAsync();
        return professional.Id;
    }
}
