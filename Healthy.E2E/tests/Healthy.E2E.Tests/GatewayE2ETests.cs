using System.Net;
using System.Text.Json;
using Healthy.E2E.Tests.Seed;
using Shouldly;
using Xunit;

namespace Healthy.E2E.Tests;

/// <summary>
/// Tests E2E contre la pile en marche (compose « full », voir Healthy.E2E/README.md). Chaque scénario attend <b>un seul</b> statut,
/// déterminé par le mode d'authentification (<see cref="GatewayE2EFixture.AuthMode"/>) : en mode Keycloak, les requêtes authentifiées
/// portent un jeton obtenu par <i>password grant</i> et une requête sans jeton reçoit 401 ; en mode Development, aucun jeton n'est exigé.
/// </summary>
[Collection(E2ECollection.Name)]
public sealed class GatewayE2ETests
{
    private const string CorrelationIdHeaderName = "X-Correlation-ID";
    private static readonly string[] BackendClusters =
        ["patient-api", "staff-api", "billing-api", "inventory-api", "medicalrecords-api", "appointment-api", "notification-api"];

    private readonly GatewayE2EFixture _fixture;
    private readonly ProfessionalPublisher _publisher;

    public GatewayE2ETests(GatewayE2EFixture fixture)
    {
        _fixture = fixture;
        _publisher = new ProfessionalPublisher(fixture);
    }

    #region Santé

    [Fact]
    public async Task Gateway_Health_Returns200_WithAllBackendsHealthy()
    {
        var response = await _fixture.GetAsync("/health", authenticated: false);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (response.Content.Headers.ContentType?.MediaType ?? "").ShouldContain("json");
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        doc.RootElement.GetProperty("status").GetString().ShouldBe("Healthy");
        var entries = doc.RootElement.GetProperty("entries");
        foreach (var cluster in BackendClusters)
            entries.GetProperty(cluster).GetProperty("status").GetString().ShouldBe("Healthy", $"backend '{cluster}'");
    }

    [Fact]
    public async Task Gateway_HealthLive_Returns200()
    {
        var response = await _fixture.GetAsync("/health/live", authenticated: false);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    #endregion

    #region Routes anonymes du contrat

    // Anomalie de l'itération 12 corrigée à l'itération 13 : la politique de repli de la Gateway refusait en 401 les routes publiques du contrat (POL-100).
    // Itération 14 : la recherche et les fiches de l'annuaire sont servies par Directory ; les cas anonymes retirés à l'itération 13 (routes non servies) sont rétablis.
    // Les statuts métier (200, 400, 404) importent peu ici : seul le refus d'authentification (401) et les erreurs serveur sont exclus.
    [Theory]
    [InlineData("/api/v1/directory/referentials/specialties")]
    [InlineData("/api/v1/consents/requirements")]
    [InlineData("/api/v1/coverage/catalog")]
    [InlineData("/api/v1/directory/search")]
    [InlineData("/api/v1/directory/search?q=pediatre&commune=yopougon&sort=fee")]
    [InlineData("/api/v1/directory/professionals/00000000-0000-0000-0000-000000000001")]
    [InlineData("/api/v1/directory/establishments/00000000-0000-0000-0000-000000000001")]
    [InlineData("/api/v1/slots?professionalId=00000000-0000-0000-0000-000000000001&actId=00000000-0000-0000-0000-000000000002")]
    public async Task Gateway_AnonymousContractRoute_WithoutToken_IsNotRefusedWith401(string path)
    {
        var response = await _fixture.GetAsync(path, authenticated: false);

        response.StatusCode.ShouldNotBe(HttpStatusCode.Unauthorized, path);
        ((int)response.StatusCode).ShouldBeLessThan(500, path);
    }

    [Fact]
    public async Task Gateway_ProtectedDirectoryRoute_WithoutToken_IsStillRefusedWith401()
    {
        // Le détail d'un référentiel (/{kind}/{code}) n'est pas anonyme : la route anonyme dédiée ne doit pas l'ouvrir.
        if (_fixture.AuthMode != E2EAuthMode.Keycloak)
            return; // en mode Development, aucune route n'exige de jeton

        var response = await _fixture.GetAsync("/api/v1/directory/referentials/specialties/x", authenticated: false);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }


    // Itération 15 (D13, CT-15-017 cas anonyme) : les créneaux libres sont servis sans jeton par Appointment, par la route anonyme `slots-v1` ; l'agenda et les plages restent protégés.
    // Le parcours complet (plage créée, créneaux visibles, blocage) et le jeu Seed étendu sont à la tâche 10.
    [Fact]
    public async Task Gateway_ListAvailableSlots_WithoutToken_AnswersEmptyForAnUnknownPractitionerAndRefusesAMalformedQuery()
    {
        var empty = await _fixture.GetAsync("/api/v1/slots?professionalId=00000000-0000-0000-0000-000000000001&actId=00000000-0000-0000-0000-000000000002", authenticated: false);
        empty.StatusCode.ShouldBe(HttpStatusCode.OK);
        using (var doc = JsonDocument.Parse(await empty.Content.ReadAsStringAsync()))
            doc.RootElement.GetArrayLength().ShouldBe(0);

        var malformed = await _fixture.GetAsync("/api/v1/slots?professionalId=not-a-guid", authenticated: false);
        malformed.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        using var problem = JsonDocument.Parse(await malformed.Content.ReadAsStringAsync());
        problem.RootElement.GetProperty("code").GetString().ShouldBe("appointment.invalid_slot_query");
    }

    [Fact]
    public async Task Gateway_AgendaAndAvailabilityRules_WithoutToken_AreRefusedWith401()
    {
        if (_fixture.AuthMode != E2EAuthMode.Keycloak)
            return; // en mode Development, aucune route n'exige de jeton

        (await _fixture.GetAsync("/api/v1/agenda?from=2027-01-04T00:00:00Z&to=2027-01-11T00:00:00Z", authenticated: false)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await _fixture.GetAsync("/api/v1/availability-rules", authenticated: false)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    #endregion

    #region Routage Gateway vers API (requêtes authentifiées)

    // Routes réellement exposées : pas de liste à la racine pour MedicalRecords et Notification (Appointment : voir le parcours « mes rendez-vous » ci-dessous).
    [Theory]
    [InlineData("/api/invoices")]
    [InlineData("/api/v1/invoices")]
    [InlineData("/api/patients")]
    [InlineData("/api/staff")]
    [InlineData("/api/items")]
    [InlineData("/api/medicalrecords/patient/00000000-0000-0000-0000-000000000001")]
    [InlineData("/api/v1/notifications")]
    public async Task Gateway_ProxiesToApi_WhenAuthenticated_Returns200Json(string path)
    {
        var response = await _fixture.GetAsync(path);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (response.Content.Headers.ContentType?.MediaType ?? "").ShouldContain("json");
    }

    [Theory]
    [InlineData("/api/nonexistent")]
    [InlineData("/api/invalid-path-12345")]
    public async Task Gateway_UnknownRoute_Returns404(string path)
    {
        var response = await _fixture.GetAsync(path);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    #endregion

    #region Forme des réponses, ProblemDetails, identifiant de corrélation

    [Fact]
    public async Task Invoices_ResponseShape_HasItemsAndPaging()
    {
        var response = await _fixture.GetAsync("/api/invoices");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (response.Content.Headers.ContentType?.MediaType ?? "").ShouldContain("json");
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = doc.RootElement;
        root.TryGetProperty("items", out _).ShouldBeTrue("Expected top-level 'items'");
        root.TryGetProperty("page", out _).ShouldBeTrue("Expected top-level 'page'");
        root.TryGetProperty("pageSize", out _).ShouldBeTrue("Expected top-level 'pageSize'");
        root.TryGetProperty("totalCount", out _).ShouldBeTrue("Expected top-level 'totalCount'");
    }

    [Fact]
    public async Task ProblemDetails_OnUnknownPatient_Returns404WithProblemJson()
    {
        var response = await _fixture.GetAsync($"/api/patients/{Guid.NewGuid()}");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        doc.RootElement.GetProperty("status").GetInt32().ShouldBe(404);
        doc.RootElement.TryGetProperty("detail", out _).ShouldBeTrue("Expected 'detail'");
    }

    [Fact]
    public async Task CorrelationId_RoundTrip_EchoedInResponse()
    {
        var correlationId = Guid.NewGuid().ToString("N");
        using var request = new HttpRequestMessage(HttpMethod.Get, "/health");
        request.Headers.TryAddWithoutValidation(CorrelationIdHeaderName, correlationId);

        var response = await _fixture.HttpClient.SendAsync(request);

        response.Headers.TryGetValues(CorrelationIdHeaderName, out var values).ShouldBeTrue("Response should include X-Correlation-ID header");
        values!.First().ShouldBe(correlationId);
    }

    #endregion

    #region Authentification

    [Fact]
    public async Task NoToken_OnProtectedRoute_ReturnsStatusOfAuthMode()
    {
        var response = await _fixture.GetAsync("/api/invoices", authenticated: false);

        // 401 en mode Keycloak ; 200 en mode Development (identité de développement administrateur).
        response.StatusCode.ShouldBe(_fixture.UnauthenticatedStatus);
        if (_fixture.AuthMode == E2EAuthMode.Keycloak)
            response.Headers.WwwAuthenticate.ToString().ShouldContain("Bearer");
    }

    [Fact]
    public async Task InvalidToken_OnProtectedRoute_ReturnsStatusOfAuthMode()
    {
        var response = await _fixture.SendAsync(HttpMethod.Get, "/api/invoices", bearerToken: "not-a-valid-token");

        // Mode Keycloak : jeton rejeté (401). Mode Development : l'en-tête est ignoré par le schéma de développement (200).
        response.StatusCode.ShouldBe(_fixture.UnauthenticatedStatus);
    }

    [Fact]
    public async Task ValidToken_OnProtectedRoute_Returns200()
    {
        if (_fixture.AuthMode == E2EAuthMode.Keycloak)
            _fixture.BearerToken.ShouldNotBeNullOrWhiteSpace("Keycloak mode requires a token (password grant)");

        var response = await _fixture.GetAsync("/api/invoices");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    #endregion

    #region CRUD d'une ressource (Patient)

    [Fact]
    public async Task Patient_CRUD_CreateGetUpdateDeleteThen404()
    {
        var unique = Guid.NewGuid().ToString("N")[..8];

        var createResponse = await _fixture.SendAsync(HttpMethod.Post, "/api/patients", new
        {
            firstName = "E2E",
            lastName = $"Patient{unique}",
            dateOfBirth = "1990-01-15",
            email = $"e2e.{unique}@example.com",
            phoneNumber = "+15550000000"
        });
        createResponse.StatusCode.ShouldBe(HttpStatusCode.Created, await createResponse.Content.ReadAsStringAsync());
        var id = await ReadIdAsync(createResponse);

        var getResponse = await _fixture.GetAsync($"/api/patients/{id}");
        getResponse.StatusCode.ShouldBe(HttpStatusCode.OK);

        var updateResponse = await _fixture.SendAsync(HttpMethod.Put, $"/api/patients/{id}", new
        {
            firstName = "E2E",
            lastName = $"Updated{unique}",
            dateOfBirth = "1990-01-15",
            email = $"e2e.updated.{unique}@example.com",
            phoneNumber = "+15550000001"
        });
        updateResponse.StatusCode.ShouldBe(HttpStatusCode.OK, await updateResponse.Content.ReadAsStringAsync());

        var deleteResponse = await _fixture.SendAsync(HttpMethod.Delete, $"/api/patients/{id}");
        deleteResponse.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var getAfterResponse = await _fixture.GetAsync($"/api/patients/{id}");
        getAfterResponse.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    #endregion

    #region Parcours inter-services (Patient, Staff, Directory, Appointment)

    // Itération 16 (D1) : l'ancien agrégat Appointment et ses routes /api/appointments sont retirés ; la lecture de « mes rendez-vous » passe par la route de la plateforme
    // (POL-120, jeton du realm patients), et le parcours entre services réserve un créneau de bout en bout. Exige le mode Keycloak.
    [Fact]
    public async Task Gateway_ListMyAppointments_WithAPatientToken_Returns200Json()
    {
        RequireKeycloakMode();
        var (_, patientToken) = await _publisher.RegisterPatientAsync();

        var response = await _publisher.SendAsync(patientToken, HttpMethod.Get, "/api/v1/appointments/mine");

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        (response.Content.Headers.ContentType?.MediaType ?? "").ShouldContain("json");
        var page = await ProfessionalPublisher.ReadAsync(response);
        page.GetProperty("items").GetArrayLength().ShouldBe(0);
    }

    // Parcours Patient (inscription), Staff (profil du praticien), Directory (fiche publiée), Appointment (plage, réservation) : le rendez-vous réservé est lu par le patient,
    // qui reçoit le SMS de confirmation (simulateur, Mailpit) et la notification de l'application de même contenu (Notification).
    [Fact]
    public async Task CrossService_PublishPractitioner_ThenPatientBooksASlot_ThenGetsItInMyAppointmentsAndIsNotified()
    {
        RequireKeycloakMode();
        var practitioner = await _publisher.PublishPractitionerAsync();
        var actId = await _publisher.WaitForPublishedActAsync(practitioner);
        var tomorrow = DateTime.UtcNow.Date.AddDays(1);
        var rule = await _publisher.CreateRuleAsync(practitioner, actId, tomorrow);
        rule.StatusCode.ShouldBe(HttpStatusCode.Created, await rule.Content.ReadAsStringAsync());

        // Depuis D8, les créneaux ne sont servis qu'une fois la fiche publiée dans la projection listings d'Appointment : lecture attendue par sondage borné.
        var from = new DateTimeOffset(tomorrow, TimeSpan.Zero);
        var slots = await _publisher.SlotsAsync(practitioner.ProfessionalId, actId, from, from.AddDays(1), untilNotEmpty: true);
        var slot = slots[0];

        var phone = PatientOtpLogin.NewPhoneNumber();
        var (patientId, patientToken) = await _publisher.RegisterPatientAsync(phone);
        var booking = await ProfessionalPublisher.WhenEligibleAsync(() => _publisher.SendAsync(patientToken, HttpMethod.Post, "/api/v1/appointments", new
        {
            professionalId = practitioner.ProfessionalId,
            siteId = practitioner.SiteId,
            actId,
            start = slot.Start.UtcDateTime.ToString("O"),
            slotId = slot.Id,
            paymentMode = "on_site"
        }, idempotent: true));
        booking.StatusCode.ShouldBe(HttpStatusCode.Created, await booking.Content.ReadAsStringAsync());
        var booked = await ProfessionalPublisher.ReadAsync(booking);
        var appointmentId = booked.GetProperty("id").GetGuid();
        var code = booked.GetProperty("code").GetString()!;

        var mine = await _publisher.SendAsync(patientToken, HttpMethod.Get, "/api/v1/appointments/mine");

        mine.StatusCode.ShouldBe(HttpStatusCode.OK, await mine.Content.ReadAsStringAsync());
        (await ProfessionalPublisher.ReadAsync(mine)).GetProperty("items").EnumerateArray()
            .Any(e => e.GetProperty("id").GetGuid() == appointmentId)
            .ShouldBeTrue($"The booked appointment of patient {patientId} should appear in GET /api/v1/appointments/mine");

        var sms = await WaitForSmsAsync(phone);
        sms.ShouldContain(code);
        sms.Length.ShouldBeLessThanOrEqualTo(160);

        JsonElement notification = default;
        await SeedWait.UntilAsync(
            "application notification of the booking",
            async () =>
            {
                var response = await _publisher.SendAsync(patientToken, HttpMethod.Get, "/api/v1/notifications");
                response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
                var found = (await ProfessionalPublisher.ReadAsync(response)).GetProperty("items").EnumerateArray()
                    .Where(n => n.GetProperty("appointmentId").GetGuid() == appointmentId).ToList();
                if (found.Count > 0)
                    notification = found[0];
                return found.Count;
            },
            count => count == 1,
            _ => "no notification",
            timeout: TimeSpan.FromSeconds(30));
        notification.GetProperty("kind").GetString().ShouldBe("appointment_confirmed");
        notification.GetProperty("body").GetString()!.Trim().ShouldBe(sms);
        (await _publisher.SendAsync(patientToken, HttpMethod.Patch, $"/api/v1/notifications/{notification.GetProperty("id").GetGuid()}/read"))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    /// <summary>Attend le SMS déposé par Notification dans Mailpit pour ce numéro et renvoie son texte.</summary>
    private static async Task<string> WaitForSmsAsync(string phone)
    {
        var mailpit = (Environment.GetEnvironmentVariable("E2E__MailpitBaseUrl") ?? "http://localhost:8025").TrimEnd('/');
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        var text = string.Empty;
        await SeedWait.UntilAsync(
            "booking SMS in Mailpit",
            async () =>
            {
                using var search = await client.GetAsync($"{mailpit}/api/v1/search?query={Uri.EscapeDataString($"to:{phone.TrimStart('+')}@sms.seneya.local")}");
                search.StatusCode.ShouldBe(HttpStatusCode.OK);
                var messages = (await ProfessionalPublisher.ReadAsync(search)).GetProperty("messages").EnumerateArray().ToList();
                if (messages.Count == 0)
                    return 0;
                using var message = await client.GetAsync($"{mailpit}/api/v1/message/{messages[0].GetProperty("ID").GetString()}");
                text = (await ProfessionalPublisher.ReadAsync(message)).GetProperty("Text").GetString()?.Trim() ?? string.Empty;
                return messages.Count;
            },
            count => count > 0,
            _ => "no SMS",
            timeout: TimeSpan.FromSeconds(60));
        return text;
    }

    private void RequireKeycloakMode()
    {
        if (_fixture.AuthMode != E2EAuthMode.Keycloak)
            throw new InvalidOperationException("The cross-service journey requires E2E:AuthMode=Keycloak.");
    }

    #endregion

    private static async Task<Guid> ReadIdAsync(HttpResponseMessage response)
    {
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("id").GetGuid();
    }
}
