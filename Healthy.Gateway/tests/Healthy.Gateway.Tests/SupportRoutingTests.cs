using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

namespace Healthy.Gateway.Tests;

/// <summary>
/// RCT-12-21 (S3) : les routes <c>/api/v1/support/...</c> sont partagées entre deux services. Deux vrais backends (Kestrel, port libre) répondent chacun leur nom :
/// <c>/api/v1/support/professionals</c> doit atteindre Staff, <c>/api/v1/support/establishments</c> Directory, quel que soit l'ordre des routes déclarées.
/// </summary>
public class SupportRoutingTests
{
    private static async Task<(WebApplication App, string Address)> StartBackendAsync(string name)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        var app = builder.Build();
        app.MapFallback(() => Results.Text(name));
        await app.StartAsync();
        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
        return (app, address);
    }

    [Theory]
    [InlineData("/api/v1/support/professionals?email=a@b.c", "staff")]
    [InlineData("/api/v1/support/establishments?ids=3f2b8c1e-0000-4000-8000-000000000001", "directory")]
    public async Task Given_SupportPath_When_Proxying_Then_TheOwningServiceAnswers(string path, string expectedBackend)
    {
        var (staff, staffAddress) = await StartBackendAsync("staff");
        await using var _staff = staff;
        var (directory, directoryAddress) = await StartBackendAsync("directory");
        await using var _directory = directory;
        await using var gateway = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("RateLimiting:Disabled", "true");
            builder.UseSetting("Authentication:Realms:Professionals:Authority", string.Empty);
            builder.UseSetting("ReverseProxy:Clusters:staff-api:Destinations:default:Address", staffAddress);
            builder.UseSetting("ReverseProxy:Clusters:directory-api:Destinations:default:Address", directoryAddress);
        });
        using var client = gateway.CreateClient();

        var response = await client.GetAsync(path);

        response.IsSuccessStatusCode.ShouldBeTrue(await response.Content.ReadAsStringAsync());
        (await response.Content.ReadAsStringAsync()).ShouldBe(expectedBackend);
    }

    /// <summary>
    /// Itération 13 (Task 9) : <c>/api/v1/support/accounts</c> est servi par Patient (et non par Staff, propriétaire du reste de <c>/api/v1/support/</c>),
    /// <c>/api/v1/consents</c> par Compliance, <c>/api/v1/patients</c> par Patient.
    /// </summary>
    [Theory]
    [InlineData("/api/v1/support/accounts?phone=%2B2250700000001", "patient")]
    [InlineData("/api/v1/support/accounts/3f2b8c1e-0000-4000-8000-000000000001/phone", "patient")]
    [InlineData("/api/v1/support/professionals?email=a@b.c", "staff")]
    [InlineData("/api/v1/consents/requirements", "compliance")]
    [InlineData("/api/v1/consents/me", "compliance")]
    [InlineData("/api/v1/patients/me", "patient")]
    public async Task Given_PatientAccountPath_When_Proxying_Then_TheOwningServiceAnswers(string path, string expectedBackend)
    {
        var (staff, staffAddress) = await StartBackendAsync("staff");
        await using var _staff = staff;
        var (patient, patientAddress) = await StartBackendAsync("patient");
        await using var _patient = patient;
        var (compliance, complianceAddress) = await StartBackendAsync("compliance");
        await using var _compliance = compliance;
        await using var gateway = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("RateLimiting:Disabled", "true");
            builder.UseSetting("Authentication:Realms:Professionals:Authority", string.Empty);
            builder.UseSetting("ReverseProxy:Clusters:staff-api:Destinations:default:Address", staffAddress);
            builder.UseSetting("ReverseProxy:Clusters:patient-api:Destinations:default:Address", patientAddress);
            builder.UseSetting("ReverseProxy:Clusters:compliance-api:Destinations:default:Address", complianceAddress);
        });
        using var client = gateway.CreateClient();

        var response = await client.GetAsync(path);

        response.IsSuccessStatusCode.ShouldBeTrue(await response.Content.ReadAsStringAsync());
        (await response.Content.ReadAsStringAsync()).ShouldBe(expectedBackend);
    }

    /// <summary>
    /// Itération 17 (D16) : les rendez-vous d'un compte sont servis par Appointment, par une route plus précise que celle de Patient, qui garde tout le reste de
    /// <c>/api/v1/support/accounts</c> (test dans les deux sens).
    /// </summary>
    [Theory]
    [InlineData("/api/v1/support/accounts/3f2b8c1e-0000-4000-8000-000000000001/appointments?page=2", "appointment")]
    [InlineData("/api/v1/support/accounts/3f2b8c1e-0000-4000-8000-000000000001", "patient")]
    [InlineData("/api/v1/support/accounts/3f2b8c1e-0000-4000-8000-000000000001/phone", "patient")]
    [InlineData("/api/v1/support/accounts?phone=%2B2250700000001", "patient")]
    [InlineData("/api/v1/support/accounts/3f2b8c1e-0000-4000-8000-000000000001/appointments/extra", "patient")]
    public async Task Given_SupportAccountPath_When_Proxying_Then_AppointmentOnlyServesTheAppointments(string path, string expectedBackend)
    {
        var (patient, patientAddress) = await StartBackendAsync("patient");
        await using var _patient = patient;
        var (appointment, appointmentAddress) = await StartBackendAsync("appointment");
        await using var _appointment = appointment;
        await using var gateway = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("RateLimiting:Disabled", "true");
            builder.UseSetting("Authentication:Realms:Professionals:Authority", string.Empty);
            builder.UseSetting("ReverseProxy:Clusters:patient-api:Destinations:default:Address", patientAddress);
            builder.UseSetting("ReverseProxy:Clusters:appointment-api:Destinations:default:Address", appointmentAddress);
        });
        using var client = gateway.CreateClient();

        (await client.GetStringAsync(path)).ShouldBe(expectedBackend);
    }
}
