using System.Net;
using System.Text.Json;
using Healthy.Directory.Domain;
using Healthy.Directory.IntegrationTests.Infrastructure;
using Healthy.Shared.Application.Common;
using Healthy.Shared.IntegrationEvents.Compliance;
using Healthy.Shared.IntegrationEvents.Staff;
using Healthy.Shared.Testing.Containers;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Healthy.Directory.IntegrationTests.Api;

/// <summary>
/// Parcours de bout en bout de l'API Directory (base réelle, rôle <c>healthy_app</c>, RLS active) : création, site, soumission, vérification par le back-office
/// (lecture de la file par le rôle système), publication sur un praticien vérifié, paramètres, suspension et référentiels. Les événements de Staff et de Compliance
/// sont remis aux gestionnaires d'intégration réels (le courtier est exercé par <c>ConsumerRoundTripTests</c>).
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class DirectoryApiTests(PostGisFixture postgis)
{
    private static readonly object OpeningHours = new { monday = new[] { "08:00-17:00" } };

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();

    [Fact]
    public async Task Given_AProfessional_When_RunningTheWholeLifecycle_Then_EachStepAnswersAsSpecified()
    {
        var database = await DirectoryDatabase.CreateAsync(postgis);
        await using var factory = new DirectoryApiFactory(database);
        using var client = factory.CreateClient();
        var professional = new TestIdentity("kc-pro-1", "professional");

        // 1. Création (POL-110, Idempotency-Key obligatoire).
        var created = await client.SendAsAsync(professional, HttpMethod.Post, "/api/v1/establishments", new { name = "Clinique Sainte-Marie", kind = "clinic", legalId = "CI-001", phone = "+2250700000000" }, idempotent: true);
        created.StatusCode.ShouldBe(HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        var establishmentId = (await ReadAsync(created)).GetProperty("id").GetGuid();
        var admin = TestIdentity.EstablishmentAdmin("kc-pro-1", establishmentId);

        // 2. getMyEstablishments lit le claim.
        var mine = await client.SendAsAsync(admin, HttpMethod.Get, "/api/v1/establishments/mine");
        mine.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ReadAsync(mine)).EnumerateArray().Select(e => e.GetProperty("id").GetGuid()).ShouldBe([establishmentId]);

        // 3. Un autre établissement actif : 404 ou 403, jamais 200 (hors portée).
        var other = admin with { ActiveEstablishment = Guid.NewGuid() };
        var outOfScope = await client.SendAsAsync(other, HttpMethod.Get, $"/api/v1/establishments/{establishmentId}");
        ((int)outOfScope.StatusCode).ShouldBeOneOf(403, 404);

        // 4. Soumission sans site : directory.missing_site.
        var noSite = await client.SendAsAsync(admin, HttpMethod.Post, $"/api/v1/establishments/{establishmentId}/submit");
        noSite.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await noSite.Content.ReadAsStringAsync()).ShouldContain("directory.missing_site");

        // 5. Site complet sans position (commune et point de repère).
        var site = await client.SendAsAsync(admin, HttpMethod.Post, $"/api/v1/establishments/{establishmentId}/sites",
            new { name = "Site principal", communeCode = "cocody", landmark = "Face a la pharmacie", openingHours = OpeningHours }, idempotent: true);
        site.StatusCode.ShouldBe(HttpStatusCode.Created, await site.Content.ReadAsStringAsync());
        (await client.SendAsAsync(admin, HttpMethod.Get, $"/api/v1/establishments/{establishmentId}/sites")).StatusCode.ShouldBe(HttpStatusCode.OK);

        // 6. Soumission sans autorisation : directory.missing_authorisation.
        var noAuthorisation = await client.SendAsAsync(admin, HttpMethod.Post, $"/api/v1/establishments/{establishmentId}/submit");
        (await noAuthorisation.Content.ReadAsStringAsync()).ShouldContain("directory.missing_authorisation");

        // 7. Compliance annonce l'autorisation ; la soumission passe.
        using (var scope = factory.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<IIntegrationEventHandler<VerificationDocumentAddedIntegrationEvent>>().HandleAsync(
                new VerificationDocumentAddedIntegrationEvent { DocumentId = Guid.NewGuid(), SubjectKind = "establishment", SubjectId = establishmentId, Kind = EstablishmentDocument.AuthorisationKind });
        }

        var submitted = await client.SendAsAsync(admin, HttpMethod.Post, $"/api/v1/establishments/{establishmentId}/submit");
        submitted.StatusCode.ShouldBe(HttpStatusCode.OK, await submitted.Content.ReadAsStringAsync());
        (await ReadAsync(submitted)).GetProperty("status").GetString().ShouldBe("pending_verification");

        // 8. Le back-office voit la file (rôle système) et le dossier ; un professionnel n'y a pas accès.
        var queue = await client.SendAsAsync(TestIdentity.Verifier, HttpMethod.Get, "/api/v1/verifications/establishments");
        queue.StatusCode.ShouldBe(HttpStatusCode.OK, await queue.Content.ReadAsStringAsync());
        (await queue.Content.ReadAsStringAsync()).ShouldContain(establishmentId.ToString());
        (await client.SendAsAsync(professional, HttpMethod.Get, "/api/v1/verifications/establishments")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        var file = await client.SendAsAsync(TestIdentity.Verifier, HttpMethod.Get, $"/api/v1/verifications/establishments/{establishmentId}");
        file.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ReadAsync(file)).GetProperty("documents").GetArrayLength().ShouldBe(1);

        // 9. Validation : verified, pas encore publié (RG-013) ; la raison est donnée.
        var verified = await client.SendAsAsync(TestIdentity.Verifier, HttpMethod.Post, $"/api/v1/establishments/{establishmentId}/verify");
        verified.StatusCode.ShouldBe(HttpStatusCode.OK, await verified.Content.ReadAsStringAsync());
        var verifiedBody = await ReadAsync(verified);
        verifiedBody.GetProperty("status").GetString().ShouldBe("verified");
        verifiedBody.GetProperty("publicationBlockers").EnumerateArray().Select(b => b.GetString()).ShouldBe(["no_verified_practitioner"]);

        // 10. Un praticien vérifié rejoint l'établissement : published.
        var professionalId = Guid.NewGuid();
        using (var scope = factory.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<IIntegrationEventHandler<ProfessionalVerifiedIntegrationEvent>>().HandleAsync(
                new ProfessionalVerifiedIntegrationEvent { ProfessionalId = professionalId, OccurredOn = DateTime.UtcNow });
            await scope.ServiceProvider.GetRequiredService<IIntegrationEventHandler<MembershipChangedIntegrationEvent>>().HandleAsync(
                new MembershipChangedIntegrationEvent
                {
                    MembershipId = Guid.NewGuid(),
                    ProfessionalId = professionalId,
                    Roles = ["practitioner"],
                    Status = "active",
                    EstablishmentId = establishmentId,
                    OccurredOn = DateTime.UtcNow
                });
        }

        var published = await client.SendAsAsync(admin, HttpMethod.Get, $"/api/v1/establishments/{establishmentId}");
        (await ReadAsync(published)).GetProperty("status").GetString().ShouldBe("published");

        // 11. Paramètres : bornes (directory.setting_out_of_bounds) puis nouvelle version.
        var outOfBounds = await client.SendAsAsync(admin, HttpMethod.Put, $"/api/v1/establishments/{establishmentId}/settings", new { bookingHorizonDays = 181 });
        outOfBounds.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await outOfBounds.Content.ReadAsStringAsync()).ShouldContain("directory.setting_out_of_bounds");
        var updated = await client.SendAsAsync(admin, HttpMethod.Put, $"/api/v1/establishments/{establishmentId}/settings", new { bookingHorizonDays = 90, depositPercent = 20 });
        updated.StatusCode.ShouldBe(HttpStatusCode.OK, await updated.Content.ReadAsStringAsync());
        var settings = await ReadAsync(updated);
        settings.GetProperty("version").GetInt32().ShouldBe(2);
        settings.GetProperty("bookingHorizonDays").GetInt32().ShouldBe(90);

        // 12. Suspension par un administrateur de la plateforme (POL-192) ; la vérificatrice n'a pas ce droit.
        var forbidden = await client.SendAsAsync(TestIdentity.Verifier, HttpMethod.Post, $"/api/v1/establishments/{establishmentId}/suspend", new { reason = "Controle", cancelUpcomingAppointments = true });
        forbidden.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        var suspended = await client.SendAsAsync(TestIdentity.PlatformAdmin, HttpMethod.Post, $"/api/v1/establishments/{establishmentId}/suspend", new { reason = "Controle sanitaire", cancelUpcomingAppointments = true });
        suspended.StatusCode.ShouldBe(HttpStatusCode.OK, await suspended.Content.ReadAsStringAsync());
        (await ReadAsync(suspended)).GetProperty("status").GetString().ShouldBe("suspended");

        // 13. Les événements de la vie de l'établissement sont dans l'outbox (publiés avec les données, D9).
        await using var connection = await DirectoryDatabase.OpenAsync(database.AdminConnectionString);
        foreach (var routingKey in new[] { "directory.establishment-created", "directory.establishment-submitted", "directory.establishment-verified", "directory.establishment-settings-changed", "directory.establishment-suspended", "directory.admin-action-recorded" })
        {
            (await DirectoryDatabase.ScalarAsync(connection, "SELECT count(*) FROM \"OutboxMessages\" WHERE \"RoutingKey\" = @key", ("key", routingKey))).ShouldBeGreaterThan(0, routingKey);
        }
    }

    [Fact]
    public async Task Given_PendingEstablishment_When_RejectingWithoutReason_Then_ReasonRequiredThenRejectedWithOne()
    {
        var database = await DirectoryDatabase.CreateAsync(postgis);
        var pending = await database.SeedEstablishmentAsync("En attente", pending: true);
        await using var factory = new DirectoryApiFactory(database);
        using var client = factory.CreateClient();

        var noReason = await client.SendAsAsync(TestIdentity.Verifier, HttpMethod.Post, $"/api/v1/establishments/{pending.EstablishmentId}/reject", new { reason = "" });
        noReason.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await noReason.Content.ReadAsStringAsync()).ShouldContain("verification.reason_required");

        var rejected = await client.SendAsAsync(TestIdentity.Verifier, HttpMethod.Post, $"/api/v1/establishments/{pending.EstablishmentId}/reject", new { reason = "Autorisation illisible" });
        rejected.StatusCode.ShouldBe(HttpStatusCode.OK, await rejected.Content.ReadAsStringAsync());
        (await ReadAsync(rejected)).GetProperty("status").GetString().ShouldBe("rejected");

        var again = await client.SendAsAsync(TestIdentity.Verifier, HttpMethod.Post, $"/api/v1/establishments/{pending.EstablishmentId}/verify");
        again.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await again.Content.ReadAsStringAsync()).ShouldContain("directory.invalid_transition");
    }

    [Fact]
    public async Task Given_EstablishmentsOfTwoAdministrators_When_PlatformAdminSearchesByName_Then_BothAreFoundWhateverTheirStatusAndDeletedOnesAreHidden()
    {
        var database = await DirectoryDatabase.CreateAsync(postgis);
        await using var factory = new DirectoryApiFactory(database);
        using var client = factory.CreateClient();

        // Deux établissements de deux administrateurs différents (test croisé), l'un publié, l'autre en brouillon, plus un supprimé et un suspendu.
        var published = await database.SeedEstablishmentAsync("Clinique Sainte-Marie");
        var draft = await database.SeedEstablishmentAsync("Polyclinique Sainte-Anne");
        var suspended = await database.SeedEstablishmentAsync("Cabinet Marie-Therese");
        var deleted = await database.SeedEstablishmentAsync("Clinique Supprimee");
        await using (var admin = await DirectoryDatabase.OpenAsync(database.AdminConnectionString))
        {
            await DirectoryDatabase.ExecuteAsync(admin, "UPDATE \"Establishments\" SET \"Status\" = 'published' WHERE \"Id\" = @id", ("id", published.EstablishmentId));
            await DirectoryDatabase.ExecuteAsync(admin, "UPDATE \"Establishments\" SET \"Status\" = 'suspended' WHERE \"Id\" = @id", ("id", suspended.EstablishmentId));
            await DirectoryDatabase.ExecuteAsync(admin, "UPDATE \"Establishments\" SET \"DeletedAt\" = now() WHERE \"Id\" = @id", ("id", deleted.EstablishmentId));
        }

        async Task<List<(Guid Id, string Name, string Status)>> SearchAsync(string q) =>
            (await ReadAsync(await client.SendAsAsync(TestIdentity.PlatformAdmin, HttpMethod.Get, $"/api/v1/admin/establishments?q={Uri.EscapeDataString(q)}")))
                .EnumerateArray().Select(e => (e.GetProperty("id").GetGuid(), e.GetProperty("name").GetString()!, e.GetProperty("status").GetString()!)).ToList();

        // Casse ignorée, « contient », tri par nom ; chaque statut est retrouvé.
        (await SearchAsync("SAINTE")).Select(r => (r.Id, r.Status)).ShouldBe([(published.EstablishmentId, "published"), (draft.EstablishmentId, "draft")]);
        (await SearchAsync("marie")).Select(r => r.Id).ShouldBe([suspended.EstablishmentId, published.EstablishmentId]);
        (await SearchAsync("marie")).Select(r => r.Status).ShouldBe(["suspended", "published"]);
        (await SearchAsync("supprimee")).ShouldBeEmpty();
        (await SearchAsync("introuvable")).ShouldBeEmpty();
        (await SearchAsync("%%")).ShouldBeEmpty();
        (await SearchAsync("_l")).ShouldBeEmpty();

        // Le résumé ne porte que l'identifiant, le nom, le type et le statut.
        var first = (await ReadAsync(await client.SendAsAsync(TestIdentity.PlatformAdmin, HttpMethod.Get, "/api/v1/admin/establishments?q=Polyclinique")))[0];
        first.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal).ShouldBe(["id", "kind", "name", "status"]);

        // Erreurs : q absent ou hors bornes (400), rôle insuffisant (403), anonyme (401).
        (await client.SendAsAsync(TestIdentity.PlatformAdmin, HttpMethod.Get, "/api/v1/admin/establishments")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await client.SendAsAsync(TestIdentity.PlatformAdmin, HttpMethod.Get, "/api/v1/admin/establishments?q=a")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await client.SendAsAsync(TestIdentity.PlatformAdmin, HttpMethod.Get, $"/api/v1/admin/establishments?q={new string('a', 101)}")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await client.SendAsAsync(TestIdentity.Verifier, HttpMethod.Get, "/api/v1/admin/establishments?q=sainte")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await client.SendAsAsync(TestIdentity.EstablishmentAdmin("kc-owner", published.EstablishmentId), HttpMethod.Get, "/api/v1/admin/establishments?q=sainte")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await client.SendAsAsync(TestIdentity.Anonymous, HttpMethod.Get, "/api/v1/admin/establishments?q=sainte")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    // RCT-12-21 (S1, S2) : l'écran Support lit les noms par identifiants ; deux établissements de deux administrateurs, un inconnu, un supprimé.
    [Fact]
    public async Task Given_EstablishmentsOfTwoAdministrators_When_SupportReadsThemByIds_Then_BothNamesAreReturnedAndUnknownOrDeletedOnesAreAbsent()
    {
        var database = await DirectoryDatabase.CreateAsync(postgis);
        await using var factory = new DirectoryApiFactory(database);
        using var client = factory.CreateClient();

        var published = await database.SeedEstablishmentAsync("Clinique Sainte-Marie");
        var draft = await database.SeedEstablishmentAsync("Polyclinique Sainte-Anne");
        var deleted = await database.SeedEstablishmentAsync("Clinique Supprimee");
        await using (var admin = await DirectoryDatabase.OpenAsync(database.AdminConnectionString))
        {
            await DirectoryDatabase.ExecuteAsync(admin, "UPDATE \"Establishments\" SET \"Status\" = 'published' WHERE \"Id\" = @id", ("id", published.EstablishmentId));
            await DirectoryDatabase.ExecuteAsync(admin, "UPDATE \"Establishments\" SET \"DeletedAt\" = now() WHERE \"Id\" = @id", ("id", deleted.EstablishmentId));
        }

        var unknown = Guid.NewGuid();
        var ids = $"{published.EstablishmentId},{draft.EstablishmentId},{unknown},{deleted.EstablishmentId},{published.EstablishmentId}";

        foreach (var caller in new[] { TestIdentity.Support, TestIdentity.PlatformAdmin })
        {
            var found = (await ReadAsync(await client.SendAsAsync(caller, HttpMethod.Get, $"/api/v1/support/establishments?ids={ids}")))
                .EnumerateArray().Select(e => (e.GetProperty("id").GetGuid(), e.GetProperty("name").GetString()!, e.GetProperty("status").GetString()!)).ToList();

            // Triés par nom ; l'inconnu et le supprimé sont absents (pas de 404) ; le doublon est dédupliqué.
            found.ShouldBe([(published.EstablishmentId, "Clinique Sainte-Marie", "published"), (draft.EstablishmentId, "Polyclinique Sainte-Anne", "draft")]);
        }

        var first = (await ReadAsync(await client.SendAsAsync(TestIdentity.Support, HttpMethod.Get, $"/api/v1/support/establishments?ids={published.EstablishmentId}")))[0];
        first.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal).ShouldBe(["id", "kind", "name", "status"]);
        (await ReadAsync(await client.SendAsAsync(TestIdentity.Support, HttpMethod.Get, $"/api/v1/support/establishments?ids={unknown}"))).GetArrayLength().ShouldBe(0);

        // Erreurs : ids absent, vide, UUID invalide, plus de 50 (400) ; rôle insuffisant (403) ; anonyme (401).
        var fiftyOne = string.Join(",", Enumerable.Range(0, 51).Select(_ => Guid.NewGuid()));
        (await client.SendAsAsync(TestIdentity.Support, HttpMethod.Get, "/api/v1/support/establishments")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await client.SendAsAsync(TestIdentity.Support, HttpMethod.Get, "/api/v1/support/establishments?ids=")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await client.SendAsAsync(TestIdentity.Support, HttpMethod.Get, "/api/v1/support/establishments?ids=not-a-uuid")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await client.SendAsAsync(TestIdentity.Support, HttpMethod.Get, $"/api/v1/support/establishments?ids={fiftyOne}")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await client.SendAsAsync(TestIdentity.Verifier, HttpMethod.Get, $"/api/v1/support/establishments?ids={published.EstablishmentId}")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await client.SendAsAsync(TestIdentity.EstablishmentAdmin("kc-owner", published.EstablishmentId), HttpMethod.Get, $"/api/v1/support/establishments?ids={published.EstablishmentId}")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await client.SendAsAsync(TestIdentity.Anonymous, HttpMethod.Get, $"/api/v1/support/establishments?ids={published.EstablishmentId}")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Given_UnknownEstablishment_When_VerifyingAsBackOffice_Then_NotFound()
    {
        var database = await DirectoryDatabase.CreateAsync(postgis);
        await using var factory = new DirectoryApiFactory(database);
        using var client = factory.CreateClient();

        var response = await client.SendAsAsync(TestIdentity.Verifier, HttpMethod.Post, $"/api/v1/establishments/{Guid.NewGuid()}/verify");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Given_Anonymous_When_ListingReferentials_Then_ActiveEntriesAreReturnedAndInactiveStayHidden()
    {
        var database = await DirectoryDatabase.CreateAsync(postgis);
        await using var factory = new DirectoryApiFactory(database);
        using var client = factory.CreateClient();

        var anonymous = await client.SendAsAsync(TestIdentity.Anonymous, HttpMethod.Get, "/api/v1/directory/referentials/professions?includeInactive=true");
        anonymous.StatusCode.ShouldBe(HttpStatusCode.OK);
        var professions = (await ReadAsync(anonymous)).EnumerateArray().ToList();
        professions.Count.ShouldBe(10);
        professions.Single(p => p.GetProperty("code").GetString() == "infirmier").GetProperty("requiresOrderRegistration").GetBoolean().ShouldBeFalse();

        (await client.SendAsAsync(TestIdentity.Anonymous, HttpMethod.Get, "/api/v1/directory/referentials/colours")).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        var deactivated = await client.SendAsAsync(TestIdentity.PlatformAdmin, HttpMethod.Put, "/api/v1/directory/referentials/specialties/orl", new { label = "ORL", active = false });
        deactivated.StatusCode.ShouldBe(HttpStatusCode.OK, await deactivated.Content.ReadAsStringAsync());
        var specialties = await client.SendAsAsync(TestIdentity.Anonymous, HttpMethod.Get, "/api/v1/directory/referentials/specialties");
        (await ReadAsync(specialties)).GetArrayLength().ShouldBe(21);
        var withInactive = await client.SendAsAsync(TestIdentity.PlatformAdmin, HttpMethod.Get, "/api/v1/directory/referentials/specialties?includeInactive=true");
        (await ReadAsync(withInactive)).GetArrayLength().ShouldBe(22);
    }

    [Fact]
    public async Task Given_AProfessional_When_CreatingWithoutIdempotencyKey_Then_TheRequestIsRefused()
    {
        var database = await DirectoryDatabase.CreateAsync(postgis);
        await using var factory = new DirectoryApiFactory(database);
        using var client = factory.CreateClient();

        var response = await client.SendAsAsync(new TestIdentity("kc-pro-2", "professional"), HttpMethod.Post, "/api/v1/establishments", new { name = "X", kind = "clinic" });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }
}
