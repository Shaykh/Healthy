using System.Net;
using System.Net.Http.Json;
using Healthy.MedicalRecords.IntegrationTests.Infrastructure;
using Healthy.Shared.Infrastructure.Authorization;
using Healthy.Shared.Testing.Containers;
using Shouldly;

namespace Healthy.MedicalRecords.IntegrationTests.Api;

/// <summary>
/// Matrice des droits sur MedicalRecords (<c>docs/SECURITE.md</c> § 3, POL-005) : 200/201 si le rôle est autorisé, 403 sinon, 401 en anonyme (CT-03-003 et CT-03-004).
/// L'API n'expose pas de liste : la lecture testée est <c>GET /api/medicalrecords/patient/{patientId}</c>.
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class MedicalRecordsAuthorizationTests(PostgreSqlFixture postgres)
{
    private static string PatientUrl => $"/api/medicalrecords/patient/{Guid.NewGuid()}";

    private static object NewRecord() => new
    {
        patientId = Guid.NewGuid(),
        recordType = "Consultation",
        title = "Consultation de suivi",
        content = "RAS",
        recordDate = "2026-11-01T09:00:00Z"
    };

    [Theory]
    [InlineData(Roles.Admin, HttpStatusCode.OK)]
    [InlineData(Roles.Doctor, HttpStatusCode.OK)]
    [InlineData(Roles.Nurse, HttpStatusCode.OK)]
    [InlineData(Roles.Receptionist, HttpStatusCode.Forbidden)]
    [InlineData(Roles.BillingStaff, HttpStatusCode.Forbidden)]
    [InlineData(Roles.User, HttpStatusCode.Forbidden)]
    public async Task Given_Role_When_GetRecordsByPatient_Then_StatusMatchesMatrix(string role, HttpStatusCode expected)
    {
        await using var host = await MedicalRecordsApiHost.StartAsync(postgres, role);

        var response = await host.Client.GetAsync(PatientUrl);

        response.StatusCode.ShouldBe(expected, await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData(Roles.Admin, HttpStatusCode.Created)]
    [InlineData(Roles.Doctor, HttpStatusCode.Created)]
    [InlineData(Roles.Nurse, HttpStatusCode.Created)]
    [InlineData(Roles.Receptionist, HttpStatusCode.Forbidden)]
    [InlineData(Roles.BillingStaff, HttpStatusCode.Forbidden)]
    [InlineData(Roles.User, HttpStatusCode.Forbidden)]
    public async Task Given_Role_When_PostRecord_Then_StatusMatchesMatrix(string role, HttpStatusCode expected)
    {
        await using var host = await MedicalRecordsApiHost.StartAsync(postgres, role);

        var response = await host.Client.PostAsJsonAsync("/api/medicalrecords", NewRecord());

        response.StatusCode.ShouldBe(expected, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Given_Anonymous_When_GetRecordsByPatient_Then_401()
    {
        await using var host = await MedicalRecordsApiHost.StartAsync(postgres);

        var response = await host.Client.GetAsync(PatientUrl);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Given_Anonymous_When_PostRecord_Then_401()
    {
        await using var host = await MedicalRecordsApiHost.StartAsync(postgres);

        var response = await host.Client.PostAsJsonAsync("/api/medicalrecords", NewRecord());

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }
}
