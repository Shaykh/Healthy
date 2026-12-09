using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Healthy.Shared.Infrastructure.Establishments;
using Healthy.Shared.IntegrationEvents.Staff;
using Healthy.Shared.Testing;
using Healthy.Shared.Testing.Containers;
using Healthy.Shared.Testing.Messaging;
using Healthy.Staff.Application.Abstractions;
using Healthy.Staff.Domain;
using Healthy.Staff.Infrastructure.Identity;
using Healthy.Staff.IntegrationTests.Infrastructure;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Shouldly;

namespace Healthy.Staff.IntegrationTests.Api;

/// <summary>
/// Synchronisation des claims Keycloak par Staff contre le Keycloak réel du dépôt, realm <c>professionals</c> importé (D7, CT-12-021) : l'adaptateur HTTP (client
/// <c>healthy-staff-admin</c>) puis le consommateur de bout en bout sur le courtier. Le conteneur Keycloak est propre à cette classe (image construite depuis <c>docker/keycloak/Dockerfile</c>).
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class IdentitySyncKeycloakTests(PostgreSqlFixture postgres, RabbitMqFixture rabbit, KeycloakFixture keycloak) : IClassFixture<KeycloakFixture>
{
    private static readonly string[] Queues =
    [
        "staff.identity-sync.professional-registered",
        "staff.identity-sync.membership-changed",
        "staff.practitioner-grant"
    ];

    private static readonly Guid EstablishmentA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid EstablishmentB = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

    [Fact]
    public async Task Given_RealKeycloak_When_TheAdapterSynchronises_Then_AttributesAndRoleFollowAndOtherAttributesSurvive()
    {
        await AssertAdapterAsync(keycloak);
    }

    private static async Task AssertAdapterAsync(KeycloakFixture keycloak)
    {
        var userId = await keycloak.CreateUserAsync($"adapter-{Guid.NewGuid():N}@example.org");
        var admin = CreateAdapter(keycloak.BaseUrl);
        var professionalId = Guid.NewGuid();

        await admin.SetProfessionalIdAsync(userId, professionalId);
        await admin.SetEstablishmentsAsync(userId, [new IdentityEstablishment(EstablishmentA, ["establishment_admin", "secretary"])]);
        await admin.SetMfaRequiredAsync(userId, true);
        // Idempotence : les mêmes valeurs, rejouées, ne changent rien.
        await admin.SetEstablishmentsAsync(userId, [new IdentityEstablishment(EstablishmentA, ["establishment_admin", "secretary"])]);
        await admin.SetMfaRequiredAsync(userId, true);

        var user = await ReadUserAsync(keycloak, userId);
        user.Attributes["professional_id"].ShouldBe(professionalId.ToString());
        EstablishmentClaims.ParseMemberships(user.Attributes["establishments"]).Single().Roles.ShouldBe(["establishment_admin", "secretary"]);
        user.Roles.ShouldContain("mfa_required");
        user.Email.ShouldNotBeNullOrEmpty("the other user fields must survive the attribute update");

        await admin.SetEstablishmentsAsync(userId, []);
        await admin.SetMfaRequiredAsync(userId, false);
        await admin.SetMfaRequiredAsync(userId, false);

        user = await ReadUserAsync(keycloak, userId);
        user.Attributes["establishments"].ShouldBe("[]");
        user.Attributes["professional_id"].ShouldBe(professionalId.ToString());
        user.Roles.ShouldNotContain("mfa_required");

        await Should.ThrowAsync<IdentityAdminException>(() => admin.SetProfessionalIdAsync(Guid.NewGuid().ToString(), professionalId));
    }

    [Fact]
    public async Task Given_MessagesOnTheBroker_When_StaffConsumesThem_Then_TheKeycloakClaimsFollowTheMembershipsAndReplayIsHarmless()
    {
        await AssertConsumerAsync(keycloak);
    }

    private async Task AssertConsumerAsync(KeycloakFixture keycloak)
    {
        var database = await StaffDatabase.CreateAsync(postgres);
        var userId = await keycloak.CreateUserAsync($"consumer-{Guid.NewGuid():N}@example.org");
        var names = MessagingTestNames.Create();
        await using var client = await RabbitMqTestClient.ConnectAsync(rabbit.ConnectionString);
        await client.CleanupAsync(names.Exchange, Queues);
        // Files pré-déclarées avec les arguments de l'hôte consommateur (DLX partagé) : sans liaison au démarrage, un message publié avant que l'hôte ne déclare ses files serait perdu.
        await DeclareConsumerQueueAsync(client, names.Exchange, "staff.identity-sync.professional-registered", "staff.professional-registered");
        await DeclareConsumerQueueAsync(client, names.Exchange, "staff.identity-sync.membership-changed", "staff.membership-changed");

        var accessor = new EstablishmentContext();
        Guid professionalId;
        MembershipLink adminLink;
        await using (var context = database.NewAppContext(accessor))
        {
            var professional = Professional.CreateShell(userId, "consumer@example.org");
            context.Professionals.Add(professional);
            professionalId = professional.Id;
            adminLink = MembershipLink.From(Membership.CreateActive(EstablishmentA, professionalId, "consumer@example.org", ["establishment_admin"], false, DateTime.UtcNow));
            context.MembershipLinks.Add(adminLink);
            await context.SaveChangesAsync();
        }

        await using var factory = new PlatformStaffApiFactory(database, rabbit.ConnectionString, names.Exchange, keycloak.BaseUrl);
        using var http = factory.CreateClient();

        // L'inscription pose professional_id, puis un changement d'appartenance pose establishments et mfa_required.
        await client.PublishRawAsync(names.Exchange, "staff.professional-registered", IntegrationEventPayload.Serialize(
            new ProfessionalRegisteredIntegrationEvent { ProfessionalId = professionalId, Email = "consumer@example.org", FirstName = "Aya", LastName = "Kouassi" }), messageId: Guid.NewGuid().ToString());
        var changed = ChangedEvent(professionalId, EstablishmentA, "active");
        await client.PublishRawAsync(names.Exchange, "staff.membership-changed", IntegrationEventPayload.Serialize(changed), messageId: Guid.NewGuid().ToString());

        await Eventually.AssertAsync(async () =>
        {
            var user = await ReadUserAsync(keycloak, userId);
            return user.Attributes.GetValueOrDefault("professional_id") == professionalId.ToString()
                && user.Attributes.GetValueOrDefault("establishments") is { } json
                && EstablishmentClaims.ParseMemberships(json).Select(m => m.Id).SequenceEqual([EstablishmentA])
                && user.Roles.Contains("mfa_required");
        }, TimeSpan.FromSeconds(60));

        // Rejeu du même message (autre identifiant de message) : même état.
        await client.PublishRawAsync(names.Exchange, "staff.membership-changed", IntegrationEventPayload.Serialize(changed), messageId: Guid.NewGuid().ToString());

        // Un second établissement sans rôle d'administrateur, puis la révocation du premier : l'attribut est recalculé en entier, mfa_required disparaît.
        await using (var context = database.NewAppContext(accessor))
        {
            var secondary = Membership.CreateActive(EstablishmentB, professionalId, "consumer@example.org", ["secretary"], false, DateTime.UtcNow);
            context.MembershipLinks.Add(MembershipLink.From(secondary));
            var tracked = await context.MembershipLinks.FindAsync(adminLink.Id);
            var revoked = Membership.CreateActive(EstablishmentA, professionalId, "consumer@example.org", ["establishment_admin"], false, DateTime.UtcNow);
            revoked.Revoke(false);
            tracked!.Apply(revoked);
            await context.SaveChangesAsync();
        }

        await client.PublishRawAsync(names.Exchange, "staff.membership-changed", IntegrationEventPayload.Serialize(ChangedEvent(professionalId, EstablishmentA, "revoked")), messageId: Guid.NewGuid().ToString());

        await Eventually.AssertAsync(async () =>
        {
            var user = await ReadUserAsync(keycloak, userId);
            return user.Attributes.GetValueOrDefault("establishments") is { } json
                && EstablishmentClaims.ParseMemberships(json) is [{ } only]
                && only.Id == EstablishmentB && only.Roles.SequenceEqual(["secretary"])
                && !user.Roles.Contains("mfa_required");
        }, TimeSpan.FromSeconds(60));

        await client.CleanupAsync(names.Exchange, Queues);
    }

    private static Task DeclareConsumerQueueAsync(RabbitMqTestClient client, string exchange, string queue, string routingKey) =>
        client.DeclareBoundQueueAsync(exchange, queue, routingKey, new Dictionary<string, object?>
        {
            ["x-dead-letter-exchange"] = "healthy.dlx",
            ["x-dead-letter-routing-key"] = queue + ".dlq"
        });

    private static MembershipChangedIntegrationEvent ChangedEvent(Guid professionalId, Guid establishmentId, string status) => new()
    {
        MembershipId = Guid.NewGuid(),
        ProfessionalId = professionalId,
        EstablishmentId = establishmentId,
        Roles = status == "active" ? ["establishment_admin"] : [],
        Status = status
    };

    private static KeycloakProfessionalIdentityAdmin CreateAdapter(string baseUrl) =>
        new(
            new HttpClient(),
            Options.Create(new KeycloakAdminOptions
            {
                BaseUrl = baseUrl,
                Realm = KeycloakFixture.Realm,
                ClientId = KeycloakFixture.StaffAdminClientId,
                ClientSecret = KeycloakFixture.StaffAdminClientSecret
            }),
            TimeProvider.System,
            NullLogger<KeycloakProfessionalIdentityAdmin>.Instance);

    private static async Task<KeycloakUserView> ReadUserAsync(KeycloakFixture keycloak, string userId)
    {
        using var admin = await keycloak.CreateAdminClientAsync();
        var user = (await admin.GetFromJsonAsync<JsonObject>($"/admin/realms/{KeycloakFixture.Realm}/users/{userId}"))!;
        var roles = (await admin.GetFromJsonAsync<JsonArray>($"/admin/realms/{KeycloakFixture.Realm}/users/{userId}/role-mappings/realm"))!;
        var attributes = (user["attributes"] as JsonObject ?? [])
            .ToDictionary(pair => pair.Key, pair => pair.Value![0]!.GetValue<string>(), StringComparer.Ordinal);
        return new KeycloakUserView(user["email"]?.GetValue<string>(), attributes, roles.Select(role => role!["name"]!.GetValue<string>()).ToList());
    }

    private sealed record KeycloakUserView(string? Email, Dictionary<string, string> Attributes, List<string> Roles);
}
