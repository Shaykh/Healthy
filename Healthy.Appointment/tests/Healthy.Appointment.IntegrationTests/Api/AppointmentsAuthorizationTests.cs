using System.Net;
using System.Net.Http.Json;
using Healthy.Appointment.IntegrationTests.Infrastructure;
using Healthy.Shared.Infrastructure.Authorization;
using Healthy.Shared.Testing.Containers;
using Shouldly;

namespace Healthy.Appointment.IntegrationTests.Api;

/// <summary>
/// Matrice des droits sur Appointments (<c>docs/SECURITE.md</c> § 3, POL-004) : 200/201 si le rôle est autorisé, 403 sinon, 401 en anonyme (CT-03-003 et CT-03-004).
/// L'API n'expose pas de liste générale : la lecture testée est <c>GET /api/appointments/patient/{patientId}</c>.
/// </summary>
[Trait("Category", "Integration")]
[Collection(IntegrationCollection.Name)]
public sealed class AppointmentsAuthorizationTests(PostgreSqlFixture postgres)
{
    private static string PatientUrl => $"/api/appointments/patient/{Guid.NewGuid()}";

    private static object NewAppointment()
    {
        var start = DateTime.UtcNow.AddDays(10);
        return new { patientId = Guid.NewGuid(), staffId = Guid.NewGuid(), staffCode = "DOC", startTime = start, endTime = start.AddMinutes(30) };
    }

    [Theory]
    [InlineData(Roles.Admin, HttpStatusCode.OK)]
    [InlineData(Roles.Doctor, HttpStatusCode.OK)]
    [InlineData(Roles.Nurse, HttpStatusCode.OK)]
    [InlineData(Roles.Receptionist, HttpStatusCode.OK)]
    [InlineData(Roles.BillingStaff, HttpStatusCode.Forbidden)]
    [InlineData(Roles.User, HttpStatusCode.Forbidden)]
    public async Task Given_Role_When_GetAppointmentsByPatient_Then_StatusMatchesMatrix(string role, HttpStatusCode expected)
    {
        await using var host = await AppointmentApiHost.StartAsync(postgres, role);

        var response = await host.Client.GetAsync(PatientUrl);

        response.StatusCode.ShouldBe(expected, await response.Content.ReadAsStringAsync());
    }

    /// <summary>
    /// Écriture : 201 pour les rôles autorisés, 403 pour les autres.
    /// </summary>
    [Theory]
    [InlineData(Roles.Admin, HttpStatusCode.Created)]
    [InlineData(Roles.Doctor, HttpStatusCode.Created)]
    [InlineData(Roles.Nurse, HttpStatusCode.Created)]
    [InlineData(Roles.Receptionist, HttpStatusCode.Created)]
    [InlineData(Roles.BillingStaff, HttpStatusCode.Forbidden)]
    [InlineData(Roles.User, HttpStatusCode.Forbidden)]
    public async Task Given_Role_When_PostAppointment_Then_StatusMatchesMatrix(string role, HttpStatusCode expected)
    {
        await using var host = await AppointmentApiHost.StartAsync(postgres, role);

        var response = await host.Client.PostAsJsonAsync("/api/appointments", NewAppointment());

        response.StatusCode.ShouldBe(expected, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Given_Anonymous_When_GetAppointmentsByPatient_Then_401()
    {
        await using var host = await AppointmentApiHost.StartAsync(postgres);

        var response = await host.Client.GetAsync(PatientUrl);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Given_Anonymous_When_PostAppointment_Then_401()
    {
        await using var host = await AppointmentApiHost.StartAsync(postgres);

        var response = await host.Client.PostAsJsonAsync("/api/appointments", NewAppointment());

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }
}
