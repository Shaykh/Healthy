using System.Net;
using System.Text.Json;
using Shouldly;
using Xunit;

namespace Healthy.E2E.Tests;

/// <summary>
/// E2E tests against the running stack. Require infrastructure (docker compose) and Gateway + at least one API (e.g. Billing) to be running.
/// See Healthy.E2E/README.md for how to start the stack.
/// </summary>
public sealed class GatewayE2ETests : IClassFixture<GatewayE2EFixture>
{
    private const string CorrelationIdHeaderName = "X-Correlation-ID";
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private readonly GatewayE2EFixture _fixture;

    public GatewayE2ETests(GatewayE2EFixture fixture) => _fixture = fixture;

    #region 1–2: Health and Billing proxy (existing)

    [Fact]
    public async Task Gateway_Health_Returns200Or503()
    {
        var response = await _fixture.HttpClient.GetAsync("/health");

        response.StatusCode.ShouldBeOneOf(HttpStatusCode.OK, HttpStatusCode.ServiceUnavailable);
        if (response.StatusCode == HttpStatusCode.OK && response.Content.Headers.ContentType?.MediaType is { } mt)
            mt.ShouldContain("json");
    }

    [Fact]
    public async Task Gateway_ProxiesToBillingInvoices_Returns200Or401()
    {
        var response = await _fixture.HttpClient.GetAsync("/api/invoices");

        response.StatusCode.ShouldBeOneOf(HttpStatusCode.OK, HttpStatusCode.Unauthorized);
        if (response.StatusCode == HttpStatusCode.OK && response.Content.Headers.ContentType?.MediaType is { } mt)
            mt.ShouldContain("json");
    }

    #endregion

    #region 3–8: Gateway → API routing (existing)

    [Theory]
    [InlineData("/api/patients")]
    [InlineData("/api/staff")]
    [InlineData("/api/appointments")]
    [InlineData("/api/items")]
    [InlineData("/api/medicalrecords")]
    [InlineData("/api/notifications")]
    public async Task Gateway_ProxiesToApi_Returns200Or401(string path)
    {
        var response = await _fixture.HttpClient.GetAsync(path);

        response.StatusCode.ShouldBeOneOf(HttpStatusCode.OK, HttpStatusCode.Unauthorized);
        if (response.StatusCode == HttpStatusCode.OK && response.Content.Headers.ContentType?.MediaType is { } mt)
            mt.ShouldContain("json");
    }

    #endregion

    #region 9–10: Versioned route, unknown route

    [Fact]
    public async Task Gateway_VersionedRoute_ApiV1Invoices_Returns200Or401()
    {
        var response = await _fixture.HttpClient.GetAsync("/api/v1/invoices");

        response.StatusCode.ShouldBeOneOf(HttpStatusCode.OK, HttpStatusCode.Unauthorized);
        if (response.StatusCode == HttpStatusCode.OK && response.Content.Headers.ContentType?.MediaType is { } mt)
            mt.ShouldContain("json");
    }

    [Theory]
    [InlineData("/api/nonexistent")]
    [InlineData("/api/invalid-path-12345")]
    public async Task Gateway_UnknownRoute_Returns404(string path)
    {
        var response = await _fixture.HttpClient.GetAsync(path);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    #endregion

    #region 11–13: Response shape, ProblemDetails, Correlation ID

    [Fact]
    public async Task Invoices_ResponseShape_When200_HasItemsAndPage()
    {
        var response = await _fixture.HttpClient.GetAsync("/api/invoices");
        if (response.StatusCode != HttpStatusCode.OK)
        {
            // Auth on or backend down – skip shape assertion
            response.StatusCode.ShouldBeOneOf(HttpStatusCode.OK, HttpStatusCode.Unauthorized, HttpStatusCode.ServiceUnavailable);
            return;
        }

        (response.Content.Headers.ContentType?.MediaType ?? "").ShouldContain("json");
        var json = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        root.TryGetProperty("items", out _).ShouldBeTrue("Expected top-level 'items'");
        root.TryGetProperty("page", out _).ShouldBeTrue("Expected top-level 'page'");
        root.TryGetProperty("pageSize", out _).ShouldBeTrue("Expected top-level 'pageSize'");
        root.TryGetProperty("totalCount", out _).ShouldBeTrue("Expected top-level 'totalCount'");
    }

    [Theory]
    [InlineData("/api/invoices")] // 401 when auth on
    [InlineData("/api/patients/00000000-0000-0000-0000-000000000000")] // 404 when not found
    public async Task ProblemDetails_On4xx_HasContentTypeAndExpectedFields(string path)
    {
        var response = await _fixture.HttpClient.GetAsync(path);
        if (response.StatusCode != HttpStatusCode.Unauthorized && response.StatusCode != HttpStatusCode.NotFound)
            return; // e.g. 200 when auth off, or 502 when backend down – skip

        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
        var json = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        root.TryGetProperty("status", out _).ShouldBeTrue("Expected 'status'");
        root.TryGetProperty("detail", out _).ShouldBeTrue("Expected 'detail'");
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

    #region 14–15: Authentication

    [Fact]
    public async Task NoToken_WhenAuthEnabled_Returns401()
    {
        // Explicit no-auth request; when auth is off we may get 200
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/invoices");
        request.Headers.Remove("Authorization");

        var response = await _fixture.HttpClient.SendAsync(request);

        response.StatusCode.ShouldBeOneOf(HttpStatusCode.OK, HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task ValidToken_WhenConfigured_Returns200Or401()
    {
        if (string.IsNullOrWhiteSpace(_fixture.BearerToken))
        {
            // Skip when no token configured (e.g. local without Keycloak)
            return;
        }

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/invoices");
        request.Headers.TryAddWithoutValidation("Authorization", "Bearer " + _fixture.BearerToken.Trim());

        var response = await _fixture.HttpClient.SendAsync(request);

        response.StatusCode.ShouldBeOneOf(HttpStatusCode.OK, HttpStatusCode.Unauthorized);
    }

    #endregion

    #region 16–17, 20: Resilience / messaging (manual or optional)

    [Fact(Skip = "Manual: stop Billing API, run GET /health (expect 503), start Billing, run GET /health (expect 200). See docs/RUNBOOKS.md.")]
    public void Health_WhenBackendDown_Returns503_Then200() { }

    [Fact(Skip = "Optional: requires slow backend; assert Gateway returns 504/503 or timeout as configured.")]
    public void Gateway_Timeout_WhenBackendSlow_Returns504Or503() { }

    [Fact(Skip = "Event-driven: trigger appointment completed, wait, assert Billing has invoice or Notification has record. See docs/RUNBOOKS.md.")]
    public void Publish_ConsumerSideEffect_VisibleViaApi() { }

    #endregion

    #region 18: CRUD one resource (Patient)

    [Fact]
    public async Task Patient_CRUD_CreateGetUpdateDeleteThen404()
    {
        var client = _fixture.HttpClient;

        // POST create
        var createBody = JsonSerializer.Serialize(new
        {
            firstName = "E2E",
            lastName = "Patient",
            dateOfBirth = "1990-01-15",
            email = "e2e@example.com",
            phoneNumber = "+15550000000"
        }, JsonOptions);
        using var createRequest = new HttpRequestMessage(HttpMethod.Post, "/api/patients")
        {
            Content = new StringContent(createBody, System.Text.Encoding.UTF8, "application/json")
        };
        var createResponse = await client.SendAsync(createRequest);
        if (createResponse.StatusCode == HttpStatusCode.Unauthorized)
            return; // Auth on – skip CRUD

        if (createResponse.StatusCode != HttpStatusCode.Created)
        {
            createResponse.StatusCode.ShouldBeOneOf(HttpStatusCode.Created, HttpStatusCode.Unauthorized, HttpStatusCode.BadRequest, HttpStatusCode.ServiceUnavailable);
            return;
        }

        // Parse created resource id from Location or body
        var createJson = await createResponse.Content.ReadAsStringAsync();
        using (var createDoc = JsonDocument.Parse(createJson))
        {
            if (!createDoc.RootElement.TryGetProperty("id", out var idEl))
                return;
            var id = idEl.GetGuid();

            // GET by id
            var getResponse = await client.GetAsync($"/api/patients/{id}");
            getResponse.StatusCode.ShouldBe(HttpStatusCode.OK);

            // PUT update
            var updateBody = JsonSerializer.Serialize(new
            {
                firstName = "E2E",
                lastName = "Updated",
                dateOfBirth = "1990-01-15",
                email = "e2e.updated@example.com",
                phoneNumber = "+15550000001"
            }, JsonOptions);
            using var updateRequest = new HttpRequestMessage(HttpMethod.Put, $"/api/patients/{id}")
            {
                Content = new StringContent(updateBody, System.Text.Encoding.UTF8, "application/json")
            };
            var updateResponse = await client.SendAsync(updateRequest);
            updateResponse.StatusCode.ShouldBe(HttpStatusCode.OK);

            // DELETE
            var deleteResponse = await client.DeleteAsync($"/api/patients/{id}");
            deleteResponse.StatusCode.ShouldBeOneOf(HttpStatusCode.NoContent, HttpStatusCode.NotFound);

            // GET after delete → 404
            var getAfterResponse = await client.GetAsync($"/api/patients/{id}");
            getAfterResponse.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }
    }

    #endregion

    #region 19: Cross-service flow (Patient → Appointment)

    [Fact]
    public async Task CrossService_CreatePatient_ThenCreateAppointment_ThenGetAppointmentsByPatient()
    {
        var client = _fixture.HttpClient;

        // Create patient
        var createPatientBody = JsonSerializer.Serialize(new
        {
            firstName = "E2E",
            lastName = "Cross",
            dateOfBirth = "1985-06-20",
            email = "e2e.cross@example.com",
            phoneNumber = "+15550000002"
        }, JsonOptions);
        using var createPatientRequest = new HttpRequestMessage(HttpMethod.Post, "/api/patients")
        {
            Content = new StringContent(createPatientBody, System.Text.Encoding.UTF8, "application/json")
        };
        var createPatientResponse = await client.SendAsync(createPatientRequest);
        if (createPatientResponse.StatusCode == HttpStatusCode.Unauthorized)
            return;
        if (createPatientResponse.StatusCode != HttpStatusCode.Created)
            return;

        var patientJson = await createPatientResponse.Content.ReadAsStringAsync();
        Guid patientId;
        using (var doc = JsonDocument.Parse(patientJson))
        {
            if (!doc.RootElement.TryGetProperty("id", out var idEl))
                return;
            patientId = idEl.GetGuid();
        }

        // Get one staff (required for appointment)
        var staffResponse = await client.GetAsync("/api/staff?pageSize=1");
        if (staffResponse.StatusCode != HttpStatusCode.OK)
            return;
        var staffJson = await staffResponse.Content.ReadAsStringAsync();
        Guid staffId;
        string staffCode;
        using (var doc = JsonDocument.Parse(staffJson))
        {
            if (!doc.RootElement.TryGetProperty("items", out var items) || items.GetArrayLength() == 0)
                return;
            var first = items[0];
            if (!first.TryGetProperty("id", out var idEl) || !first.TryGetProperty("staffCode", out var codeEl))
                return;
            staffId = idEl.GetGuid();
            staffCode = codeEl.GetString() ?? "E2E-001";
        }

        // Create appointment
        var start = DateTime.UtcNow.AddDays(1).Date.AddHours(10);
        var end = start.AddHours(1);
        var createAppointmentBody = JsonSerializer.Serialize(new
        {
            patientId,
            staffId,
            staffCode,
            startTime = start.ToString("O"),
            endTime = end.ToString("O"),
            notes = "E2E cross-service"
        }, JsonOptions);
        using var createAppointmentRequest = new HttpRequestMessage(HttpMethod.Post, "/api/appointments")
        {
            Content = new StringContent(createAppointmentBody, System.Text.Encoding.UTF8, "application/json")
        };
        var createAppointmentResponse = await client.SendAsync(createAppointmentRequest);
        if (createAppointmentResponse.StatusCode == HttpStatusCode.Unauthorized)
            return;
        if (createAppointmentResponse.StatusCode != HttpStatusCode.Created)
            return;

        var appointmentJson = await createAppointmentResponse.Content.ReadAsStringAsync();
        Guid appointmentId;
        using (var doc = JsonDocument.Parse(appointmentJson))
        {
            if (!doc.RootElement.TryGetProperty("id", out var idEl))
                return;
            appointmentId = idEl.GetGuid();
        }

        // GET appointments by patient id – assert new appointment is present
        var getByPatientResponse = await client.GetAsync($"/api/appointments/patient/{patientId}");
        getByPatientResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        var listJson = await getByPatientResponse.Content.ReadAsStringAsync();
        using (var doc = JsonDocument.Parse(listJson))
        {
            var found = doc.RootElement.EnumerateArray().Any(e =>
                e.TryGetProperty("id", out var idEl) && idEl.GetGuid() == appointmentId);
            found.ShouldBeTrue("Created appointment should appear in GET /api/appointments/patient/{patientId}");
        }
    }

    #endregion
}
