using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Healthy.Shared.Testing.Containers;
using Healthy.Staff.IntegrationTests.Infrastructure;
using Npgsql;
using Shouldly;

namespace Healthy.Staff.IntegrationTests.Api;

/// <summary>
/// Scénario de la plateforme sur PostgreSQL sous <c>healthy_app</c> (RLS) : profil, vérification, invitation, acceptation, actes et recherche du support. L'API est démarrée
/// sans courtier : les événements s'écrivent dans l'outbox, qui est lue directement pour récupérer le lien d'invitation et le journal d'audit.
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class PlatformApiTests(PostgreSqlFixture postgres)
{
    private static readonly object Profile = new
    {
        firstName = "Awa",
        lastName = "Kouassi",
        profession = "medecin",
        specialtyCodes = new[] { "cardiologie" },
        orderNumber = "CI-0042"
    };

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response) =>
        JsonSerializer.Deserialize<JsonElement>(await response.Content.ReadAsStringAsync());

    private static async Task<List<string>> OutboxPayloadsAsync(StaffDatabase database, string routingKey)
    {
        await using var connection = await StaffDatabase.OpenAsync(database.AdminConnectionString);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT \"PayloadJson\" FROM \"OutboxMessages\" WHERE \"RoutingKey\" = @key ORDER BY \"CreatedAtUtc\"";
        command.Parameters.AddWithValue("key", routingKey);
        var payloads = new List<string>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
            payloads.Add(reader.GetString(0));
        return payloads;
    }

    private static async Task AddDocumentAsync(StaffDatabase database, Guid professionalId, string kind)
    {
        await using var connection = await StaffDatabase.OpenAsync(database.AdminConnectionString);
        await StaffDatabase.ExecuteAsync(
            connection,
            "INSERT INTO \"ProfessionalDocuments\" (\"Id\", \"ProfessionalId\", \"Kind\") VALUES (@id, @pro, @kind)",
            ("id", Guid.NewGuid()), ("pro", professionalId), ("kind", kind));
    }

    [Fact]
    public async Task Given_ProfessionalAndAnEstablishmentAdmin_When_RunningTheOnboardingScenario_Then_EachStepRespectsTheContract()
    {
        var database = await StaffDatabase.CreateAsync(postgres);
        await using var factory = new PlatformStaffApiFactory(database);
        using var http = factory.CreateClient();
        var awa = TestIdentity.Professional("kc-awa", "awa.kouassi@example.org");

        // Profil : création puis lecture ; un profil inexistant d'un autre compte reste en 404.
        (await http.SendAsAsync(TestIdentity.Professional("kc-nobody", "nobody@example.org"), HttpMethod.Get, "/api/v1/professionals/me")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var saved = await http.SendAsAsync(awa, HttpMethod.Put, "/api/v1/professionals/me", Profile);
        saved.StatusCode.ShouldBe(HttpStatusCode.OK, await saved.Content.ReadAsStringAsync());
        var profile = await ReadAsync(saved);
        var professionalId = profile.GetProperty("id").GetGuid();
        profile.GetProperty("verificationStatus").GetString().ShouldBe("draft");

        // Itération 14 : l'événement de profil public part à l'inscription, sans e-mail.
        var changed = JsonSerializer.Deserialize<JsonElement>((await OutboxPayloadsAsync(database, "staff.professional-profile-changed")).Single());
        changed.GetProperty("displayName").GetString().ShouldBe("Awa Kouassi");
        changed.GetProperty("professionalId").GetGuid().ShouldBe(professionalId);
        changed.ToString().ShouldNotContain("@");

        // Soumission sans justificatif : 400 staff.missing_document ; puis avec les justificatifs projetés.
        var incomplete = await http.SendAsAsync(awa, HttpMethod.Post, "/api/v1/professionals/me/submit");
        incomplete.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var incompleteProblem = await ReadAsync(incomplete);
        incompleteProblem.GetProperty("code").GetString().ShouldBe("staff.missing_document");
        incompleteProblem.GetProperty("missingDocuments").EnumerateArray().Select(kind => kind.GetString())
            .ShouldBe(["diploma", "identity", "order_registration"]);
        foreach (var kind in new[] { "diploma", "identity", "order_registration" })
            await AddDocumentAsync(database, professionalId, kind);
        (await http.SendAsAsync(awa, HttpMethod.Post, "/api/v1/professionals/me/submit")).StatusCode.ShouldBe(HttpStatusCode.OK);

        // File de vérification et vérification par la plateforme ; un professionnel simple n'y a pas accès.
        (await http.SendAsAsync(awa, HttpMethod.Get, "/api/v1/verifications/professionals")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        var queue = await ReadAsync(await http.SendAsAsync(TestIdentity.Verifier, HttpMethod.Get, "/api/v1/verifications/professionals"));
        queue.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("subjectId").GetGuid()).ShouldContain(professionalId);
        var verified = await http.SendAsAsync(TestIdentity.Verifier, HttpMethod.Post, $"/api/v1/professionals/{professionalId}/verify");
        verified.StatusCode.ShouldBe(HttpStatusCode.OK, await verified.Content.ReadAsStringAsync());
        (await OutboxPayloadsAsync(database, "staff.professional-verified")).Count.ShouldBe(1);

        // Invitation par l'administrateur d'un établissement : le lien porte le jeton, l'adresse du compte est exigée à la lecture et à l'acceptation.
        var establishmentId = Guid.NewGuid();
        var admin = TestIdentity.Member("kc-admin", "admin@clinique.example.org", establishmentId, "establishment_admin", Guid.NewGuid());
        var invited = await http.SendAsAsync(admin, HttpMethod.Post, "/api/v1/memberships", new { professionalEmail = "Awa.Kouassi@example.org", roles = new[] { "practitioner" } }, idempotent: true);
        invited.StatusCode.ShouldBe(HttpStatusCode.Created, await invited.Content.ReadAsStringAsync());
        var membershipId = (await ReadAsync(invited)).GetProperty("id").GetGuid();

        var link = JsonSerializer.Deserialize<JsonElement>((await OutboxPayloadsAsync(database, "staff.member-invited")).Single()).GetProperty("invitationLink").GetString()!;
        link.ShouldStartWith("https://pro.example.org/invitation/");
        var token = Regex.Match(link, "[^/]+$").Value;

        (await http.SendAsAsync(TestIdentity.Professional("kc-other", "other@example.org"), HttpMethod.Get, $"/api/v1/invitations/{token}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await http.SendAsAsync(awa, HttpMethod.Get, $"/api/v1/invitations/{token}")).StatusCode.ShouldBe(HttpStatusCode.OK);
        var accepted = await http.SendAsAsync(awa, HttpMethod.Post, $"/api/v1/invitations/{token}/accept", idempotent: true);
        accepted.StatusCode.ShouldBe(HttpStatusCode.OK, await accepted.Content.ReadAsStringAsync());
        (await ReadAsync(accepted)).GetProperty("status").GetString().ShouldBe("active");

        // Un établissement tiers ne voit pas l'appartenance (404) ; l'administrateur la voit dans la liste.
        var outsider = TestIdentity.Member("kc-outsider", "out@example.org", Guid.NewGuid(), "establishment_admin");
        (await http.SendAsAsync(outsider, HttpMethod.Put, $"/api/v1/memberships/{membershipId}", new { roles = new[] { "secretary" } })).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var members = await ReadAsync(await http.SendAsAsync(admin, HttpMethod.Get, "/api/v1/memberships"));
        members.EnumerateArray().Select(m => m.GetProperty("id").GetGuid()).ShouldContain(membershipId);

        // Actes : le praticien crée un acte pour son propre agenda ; un autre praticien ne le peut pas (404) ; l'administrateur le peut.
        var practitioner = TestIdentity.Member("kc-awa", "awa.kouassi@example.org", establishmentId, "practitioner", professionalId);
        var act = new { professionalId, label = "Consultation", durationMinutes = 30, feeXof = 5000, depositXof = 1000, cmuCovered = true, onlineBooking = true };
        var created = await http.SendAsAsync(practitioner, HttpMethod.Post, "/api/v1/acts", act, idempotent: true);
        created.StatusCode.ShouldBe(HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        var colleague = TestIdentity.Member("kc-colleague", "c@example.org", establishmentId, "practitioner", Guid.NewGuid());
        (await http.SendAsAsync(colleague, HttpMethod.Post, "/api/v1/acts", act, idempotent: true)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await http.SendAsAsync(admin, HttpMethod.Post, "/api/v1/acts", act with { label = "Suivi" }, idempotent: true)).StatusCode.ShouldBe(HttpStatusCode.Created);
        // Décision du point d'arrêt 3 : un professionnel qui n'est pas praticien actif de l'établissement est refusé (404), même par l'administrateur.
        (await http.SendAsAsync(admin, HttpMethod.Post, "/api/v1/acts", act with { professionalId = Guid.NewGuid() }, idempotent: true)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await ReadAsync(await http.SendAsAsync(practitioner, HttpMethod.Get, "/api/v1/acts"))).GetArrayLength().ShouldBe(2);
        (await OutboxPayloadsAsync(database, "staff.act-changed")).Count.ShouldBe(2);
    }

    [Fact]
    public async Task Given_SupportAgent_When_SearchingByEmail_Then_TheViewIsAuditedWithoutTheAddress()
    {
        var database = await StaffDatabase.CreateAsync(postgres);
        await using var factory = new PlatformStaffApiFactory(database);
        using var http = factory.CreateClient();
        var awa = TestIdentity.Professional("kc-awa-support", "awa.support@example.org");
        (await http.SendAsAsync(awa, HttpMethod.Put, "/api/v1/professionals/me", Profile)).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await http.SendAsAsync(awa, HttpMethod.Get, "/api/v1/support/professionals?email=awa.support@example.org")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        var found = await http.SendAsAsync(TestIdentity.Support, HttpMethod.Get, "/api/v1/support/professionals?email=Awa.Support@example.org");
        found.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ReadAsync(found)).GetArrayLength().ShouldBe(1);
        (await ReadAsync(await http.SendAsAsync(TestIdentity.Support, HttpMethod.Get, "/api/v1/support/professionals?email=unknown@example.org"))).GetArrayLength().ShouldBe(0);

        var audits = await OutboxPayloadsAsync(database, "staff.admin-action-recorded");
        audits.Count.ShouldBe(2);
        audits.ShouldAllBe(payload => payload.Contains("support-view") && !payload.Contains("example.org", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Given_PlatformAdmin_When_SearchingProfessionals_Then_AnyStatusIsFoundByNameOrEmailWithinTheContractRules()
    {
        var database = await StaffDatabase.CreateAsync(postgres);
        await using var factory = new PlatformStaffApiFactory(database);
        using var http = factory.CreateClient();
        var admin = TestIdentity.PlatformAdmin;

        async Task<Guid> CreateAsync(string subject, string email, string firstName, string lastName)
        {
            var saved = await http.SendAsAsync(TestIdentity.Professional(subject, email), HttpMethod.Put, "/api/v1/professionals/me", new { firstName, lastName, profession = "medecin", specialtyCodes = new[] { "cardiologie" }, orderNumber = "CI-0042" });
            saved.StatusCode.ShouldBe(HttpStatusCode.OK, await saved.Content.ReadAsStringAsync());
            return (await ReadAsync(saved)).GetProperty("id").GetGuid();
        }

        var awa = await CreateAsync("kc-search-awa", "awa.search@example.org", "Awa", "Kouassi");
        await CreateAsync("kc-search-koffi", "koffi.zoro@example.org", "Koffi", "Zoro");
        await CreateAsync("kc-search-ama", "ama.kouame@example.org", "Ama", "Kouamé");
        await AddDocumentAsync(database, awa, "diploma");

        // Casse ignorée, « contient », prénom, nom, « prénom nom » et e-mail ; tri par nom puis prénom.
        async Task<List<string>> SearchAsync(string q) =>
            (await ReadAsync(await http.SendAsAsync(admin, HttpMethod.Get, $"/api/v1/admin/professionals?q={Uri.EscapeDataString(q)}")))
                .EnumerateArray().Select(e => e.GetProperty("lastName").GetString()!).ToList();

        (await SearchAsync("KOUASSI")).ShouldBe(["Kouassi"]);
        (await SearchAsync("kou")).ShouldBe(["Kouamé", "Kouassi"]);
        (await SearchAsync("wa kou")).ShouldBe(["Kouassi"]);
        (await SearchAsync("zoro@EXAMPLE")).ShouldBe(["Zoro"]);
        (await SearchAsync("introuvable")).ShouldBeEmpty();
        (await SearchAsync("%%")).ShouldBeEmpty();
        (await SearchAsync("_o")).ShouldBeEmpty();

        // Le résumé porte le statut réel et l'e-mail, rien d'autre (ni justificatif, ni appartenance).
        var summary = (await ReadAsync(await http.SendAsAsync(admin, HttpMethod.Get, "/api/v1/admin/professionals?q=awa.search")))[0];
        summary.GetProperty("id").GetGuid().ShouldBe(awa);
        summary.GetProperty("email").GetString().ShouldBe("awa.search@example.org");
        summary.GetProperty("verificationStatus").GetString().ShouldBe("draft");
        summary.TryGetProperty("memberships", out _).ShouldBeFalse();
        summary.TryGetProperty("documents", out _).ShouldBeFalse();

        // Au plus 20 résultats.
        foreach (var index in Enumerable.Range(0, 22))
            await CreateAsync($"kc-search-bulk-{index}", $"bulk{index}@example.org", "Bulk", $"Nom{index:00}");
        (await SearchAsync("bulk")).Count.ShouldBe(20);

        // Erreurs : q absent ou hors bornes (400), rôle insuffisant (403) ; aucune entrée au journal d'audit.
        (await http.SendAsAsync(admin, HttpMethod.Get, "/api/v1/admin/professionals")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await http.SendAsAsync(admin, HttpMethod.Get, "/api/v1/admin/professionals?q=a")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await http.SendAsAsync(admin, HttpMethod.Get, $"/api/v1/admin/professionals?q={new string('a', 101)}")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await http.SendAsAsync(TestIdentity.Support, HttpMethod.Get, "/api/v1/admin/professionals?q=kouassi")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await http.SendAsAsync(TestIdentity.Professional("kc-search-awa", "awa.search@example.org"), HttpMethod.Get, "/api/v1/admin/professionals?q=kouassi")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await OutboxPayloadsAsync(database, "staff.admin-action-recorded")).ShouldBeEmpty();
    }

    [Fact]
    public async Task Given_AnonymousCaller_When_CallingPlatformRoutes_Then_TheyAreRefused()
    {
        var database = await StaffDatabase.CreateAsync(postgres);
        await using var factory = new PlatformStaffApiFactory(database);
        using var http = factory.CreateClient();

        foreach (var url in new[] { "/api/v1/professionals/me", "/api/v1/memberships", "/api/v1/acts", "/api/v1/verifications/professionals" })
            (await http.SendAsAsync(TestIdentity.Anonymous, HttpMethod.Get, url)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized, url);
    }
}
