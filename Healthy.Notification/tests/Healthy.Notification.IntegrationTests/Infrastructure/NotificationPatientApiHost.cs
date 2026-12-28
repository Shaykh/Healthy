using System.Security.Claims;
using System.Text.Encodings.Web;
using Healthy.Notification.Domain.Entities;
using Healthy.Notification.Infrastructure.Persistence;
using Healthy.Shared.Testing.Containers;
using Healthy.Shared.Testing.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Healthy.Notification.IntegrationTests.Infrastructure;

/// <summary>Authentification de test : <c>X-Test-Sub</c> (compte) et <c>X-Test-Patient</c> (claim <c>patient_id</c>) remplacent le jeton de Keycloak.</summary>
public sealed class PatientTestAuthenticationHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "PatientTest";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue("X-Test-Sub", out var sub))
            return Task.FromResult(AuthenticateResult.NoResult());

        var claims = new List<Claim> { new("sub", sub.ToString()), new(ClaimTypes.Name, sub.ToString()) };
        if (Request.Headers.TryGetValue("X-Test-Patient", out var patient))
        {
            claims.Add(new Claim("patient_id", patient.ToString()));
            claims.Add(new Claim(ClaimTypes.Role, "patient")); // rôle des jetons du realm patients (POL-120)
        }

        var identity = new ClaimsIdentity(claims, SchemeName, ClaimTypes.Name, ClaimTypes.Role);
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName)));
    }
}

/// <summary>API sans courtier, migrée sous <c>healthy_migrator</c> et servie sous <c>healthy_app</c> (RLS active).</summary>
public sealed class NotificationPatientApiFactory(string adminConnectionString)
    : ApiFactoryBase<Program, NotificationDbContext>(PostgreSqlFixture.ToAppConnectionString(adminConnectionString), string.Empty, string.Empty)
{
    protected override bool UseTestAuthentication => false;

    protected override string MigrationConnectionString => PostgreSqlFixture.ToMigratorConnectionString(adminConnectionString);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("Notification:Delivery:Enabled", "false");
        builder.ConfigureTestServices(services =>
            services.AddAuthentication(options =>
                {
                    options.DefaultScheme = PatientTestAuthenticationHandler.SchemeName;
                    options.DefaultAuthenticateScheme = PatientTestAuthenticationHandler.SchemeName;
                    options.DefaultChallengeScheme = PatientTestAuthenticationHandler.SchemeName;
                    options.DefaultForbidScheme = PatientTestAuthenticationHandler.SchemeName;
                })
                .AddScheme<AuthenticationSchemeOptions, PatientTestAuthenticationHandler>(PatientTestAuthenticationHandler.SchemeName, _ => { }));
    }
}

/// <summary>Hôte de test jetable des routes patient : base neuve, semis des notifications par connexion d'administration.</summary>
public sealed class NotificationPatientApiHost : IAsyncDisposable
{
    private readonly NotificationPatientApiFactory _factory;
    private readonly string _adminConnectionString;

    private NotificationPatientApiHost(NotificationPatientApiFactory factory, string adminConnectionString)
    {
        _factory = factory;
        _adminConnectionString = adminConnectionString;
    }

    public static async Task<NotificationPatientApiHost> StartAsync(PostgreSqlFixture postgres)
    {
        var admin = await postgres.CreateDatabaseAsync("notification_patient_api_it");
        var factory = new NotificationPatientApiFactory(admin);
        _ = factory.Services;
        return new NotificationPatientApiHost(factory, admin);
    }

    /// <summary>Client d'un compte : avec <paramref name="patientId"/>, le claim <c>patient_id</c> est posé.</summary>
    public HttpClient CreateClient(Guid? patientId, bool anonymous = false)
    {
        var client = _factory.CreateClient();
        if (anonymous)
            return client;

        client.DefaultRequestHeaders.Add("X-Test-Sub", "kc-" + (patientId ?? Guid.NewGuid()));
        if (patientId is { } id)
            client.DefaultRequestHeaders.Add("X-Test-Patient", id.ToString());
        return client;
    }

    public async Task SeedAsync(params AppNotification[] notifications)
    {
        var options = new Microsoft.EntityFrameworkCore.DbContextOptionsBuilder<NotificationDbContext>();
        Microsoft.EntityFrameworkCore.NpgsqlDbContextOptionsBuilderExtensions.UseNpgsql(options, _adminConnectionString);
        await using var context = new NotificationDbContext(options.Options);
        context.AppNotifications.AddRange(notifications);
        await context.SaveChangesAsync();
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();
}
