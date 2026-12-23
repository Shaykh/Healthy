using System.Net;
using System.Text.Json;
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

    public GatewayE2ETests(GatewayE2EFixture fixture) => _fixture = fixture;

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

    // Routes réellement exposées : pas de liste à la racine pour Appointment, MedicalRecords et Notification.
    [Theory]
    [InlineData("/api/invoices")]
    [InlineData("/api/v1/invoices")]
    [InlineData("/api/patients")]
    [InlineData("/api/staff")]
    [InlineData("/api/items")]
    [InlineData("/api/appointments/patient/00000000-0000-0000-0000-000000000001")]
    [InlineData("/api/medicalrecords/patient/00000000-0000-0000-0000-000000000001")]
    [InlineData("/api/notifications?targetId=00000000-0000-0000-0000-000000000001")]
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

    #region Parcours inter-services (Patient, Staff, Appointment, Billing)

    [Fact]
    public async Task CrossService_CreatePatient_ThenCreateAppointment_ThenGetAppointmentsByPatient()
    {
        var (patientId, _, _, appointmentId) = await CreateAppointmentAsync();

        var getByPatientResponse = await _fixture.GetAsync($"/api/appointments/patient/{patientId}");

        getByPatientResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var doc = JsonDocument.Parse(await getByPatientResponse.Content.ReadAsStringAsync());
        doc.RootElement.EnumerateArray()
            .Any(e => e.GetProperty("id").GetGuid() == appointmentId)
            .ShouldBeTrue("Created appointment should appear in GET /api/appointments/patient/{patientId}");
    }

    // Événement appointment.completed : Appointment (outbox) -> RabbitMQ -> Billing crée une facture brouillon, visible par la Gateway.
    [Fact]
    public async Task Publish_AppointmentCompleted_InvoiceVisibleViaGateway()
    {
        var (patientId, _, _, appointmentId) = await CreateAppointmentAsync();

        var confirmResponse = await _fixture.SendAsync(HttpMethod.Post, $"/api/appointments/{appointmentId}/confirm");
        confirmResponse.StatusCode.ShouldBe(HttpStatusCode.NoContent, await confirmResponse.Content.ReadAsStringAsync());
        var completeResponse = await _fixture.SendAsync(HttpMethod.Post, $"/api/appointments/{appointmentId}/complete");
        completeResponse.StatusCode.ShouldBe(HttpStatusCode.NoContent, await completeResponse.Content.ReadAsStringAsync());

        var deadline = DateTime.UtcNow.AddSeconds(15);
        Guid? invoiceAppointmentId = null;
        while (DateTime.UtcNow < deadline)
        {
            var listResponse = await _fixture.GetAsync($"/api/invoices?patientId={patientId}");
            listResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
            using var doc = JsonDocument.Parse(await listResponse.Content.ReadAsStringAsync());
            var match = doc.RootElement.GetProperty("items").EnumerateArray()
                .Where(i => i.TryGetProperty("appointmentId", out var a) && a.ValueKind == JsonValueKind.String && a.GetGuid() == appointmentId)
                .ToList();
            if (match.Count > 0)
            {
                invoiceAppointmentId = match[0].GetProperty("appointmentId").GetGuid();
                break;
            }

            await Task.Delay(500);
        }

        invoiceAppointmentId.ShouldBe(appointmentId, "A draft invoice should be created for the completed appointment within 15 seconds");
    }

    #endregion

    /// <summary>Crée un patient, un membre du personnel médical et un rendez-vous ; chaque étape doit réussir (201).</summary>
    private async Task<(Guid PatientId, Guid StaffId, string StaffCode, Guid AppointmentId)> CreateAppointmentAsync()
    {
        var unique = Guid.NewGuid().ToString("N")[..8];

        var patientResponse = await _fixture.SendAsync(HttpMethod.Post, "/api/patients", new
        {
            firstName = "E2E",
            lastName = $"Cross{unique}",
            dateOfBirth = "1985-06-20",
            email = $"e2e.cross.{unique}@example.com",
            phoneNumber = "+15550000002"
        });
        patientResponse.StatusCode.ShouldBe(HttpStatusCode.Created, await patientResponse.Content.ReadAsStringAsync());
        var patientId = await ReadIdAsync(patientResponse);

        var staffResponse = await _fixture.SendAsync(HttpMethod.Post, "/api/staff", new
        {
            firstName = "E2E",
            lastName = $"Doctor{unique}",
            staffType = "Medical",
            role = "Doctor",
            department = "Emergency",
            specialties = Array.Empty<string>(),
            schedule = Array.Empty<object>(),
            email = $"e2e.doctor.{unique}@example.com"
        });
        staffResponse.StatusCode.ShouldBe(HttpStatusCode.Created, await staffResponse.Content.ReadAsStringAsync());
        using var staffDoc = JsonDocument.Parse(await staffResponse.Content.ReadAsStringAsync());
        var staffId = staffDoc.RootElement.GetProperty("id").GetGuid();
        // Le code du personnel d'un rendez-vous (10 caractères au plus) entre dans le code du rendez-vous, qui est unique : il n'est
        // pas exposé par l'API Staff, on en fournit un code de test unique par parcours.
        var staffCode = $"E{unique}";

        var start = DateTime.UtcNow.AddDays(1).Date.AddHours(10).AddMinutes(Random.Shared.Next(0, 600));
        var appointmentResponse = await _fixture.SendAsync(HttpMethod.Post, "/api/appointments", new
        {
            patientId,
            staffId,
            staffCode,
            startTime = start.ToString("O"),
            endTime = start.AddMinutes(30).ToString("O"),
            notes = "E2E cross-service"
        });
        appointmentResponse.StatusCode.ShouldBe(HttpStatusCode.Created, await appointmentResponse.Content.ReadAsStringAsync());
        var appointmentId = await ReadIdAsync(appointmentResponse);

        return (patientId, staffId, staffCode, appointmentId);
    }

    private static async Task<Guid> ReadIdAsync(HttpResponseMessage response)
    {
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("id").GetGuid();
    }
}
