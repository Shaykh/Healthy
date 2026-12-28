using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Healthy.Appointment.Infrastructure.Persistence;
using Healthy.Shared.Testing.Containers;
using Healthy.Shared.Testing.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Healthy.Appointment.IntegrationTests.Agenda;

/// <summary>
/// Authentification de test d'Appointment : le jeton de Keycloak est remplacé par des en-têtes (<c>X-Test-Sub</c>, <c>X-Test-Roles</c>, <c>X-Test-Patient</c> : claim <c>patient_id</c>, <c>X-Test-Professional</c> :
/// claim <c>professional_id</c>, <c>X-Test-Establishments</c> : JSON du claim <c>establishments</c>).
/// </summary>
public sealed class AgendaTestAuthenticationHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "AgendaTest";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue("X-Test-Sub", out var sub))
            return Task.FromResult(AuthenticateResult.NoResult());

        var claims = new List<Claim> { new("sub", sub.ToString()), new(ClaimTypes.Name, sub.ToString()) };
        if (Request.Headers.TryGetValue("X-Test-Roles", out var roles))
            claims.AddRange(roles.ToString().Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Select(r => new Claim(ClaimTypes.Role, r)));
        if (Request.Headers.TryGetValue("X-Test-Patient", out var patient))
            claims.Add(new Claim("patient_id", patient.ToString()));
        if (Request.Headers.TryGetValue("X-Test-Professional", out var professional))
            claims.Add(new Claim("professional_id", professional.ToString()));
        if (Request.Headers.TryGetValue("X-Test-Establishments", out var establishments))
            claims.Add(new Claim("establishments", establishments.ToString()));

        var identity = new ClaimsIdentity(claims, SchemeName, ClaimTypes.Name, ClaimTypes.Role);
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName)));
    }
}

/// <summary>Fabrique de l'API Appointment pour l'agenda : migrée sous <c>healthy_migrator</c>, servie sous <c>healthy_app</c>, vue lue par <c>healthy_appointment_system</c> ; sans courtier par défaut, avec un courtier et un exchange unique pour les tests de messagerie.</summary>
public sealed class AgendaApiFactory(AgendaDatabase database, string? rabbitConnectionString = null, string? exchange = null)
    : ApiFactoryBase<Program, AppointmentDbContext>(database.AppConnectionString, rabbitConnectionString ?? string.Empty, exchange ?? string.Empty)
{
    protected override bool UseTestAuthentication => false;

    protected override string MigrationConnectionString => PostgreSqlFixture.ToMigratorConnectionString(database.AdminConnectionString);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("ConnectionStrings:AppointmentSystem", database.SystemConnectionString);
        // La tâche horaire de recalcul est pilotée par les tests (RunOnceAsync) : elle ne tourne pas d'elle-même pendant les scénarios.
        builder.UseSetting("Agenda:NextAvailability:Enabled", "false");
        builder.ConfigureTestServices(services =>
            services.AddAuthentication(options =>
                {
                    options.DefaultScheme = AgendaTestAuthenticationHandler.SchemeName;
                    options.DefaultAuthenticateScheme = AgendaTestAuthenticationHandler.SchemeName;
                    options.DefaultChallengeScheme = AgendaTestAuthenticationHandler.SchemeName;
                    options.DefaultForbidScheme = AgendaTestAuthenticationHandler.SchemeName;
                })
                .AddScheme<AuthenticationSchemeOptions, AgendaTestAuthenticationHandler>(AgendaTestAuthenticationHandler.SchemeName, _ => { }));
    }
}

/// <summary>Identité de test : professionnel avec ses rôles dans un établissement actif.</summary>
public sealed record AgendaIdentity(string Subject, Guid? ProfessionalId, Guid Establishment, params string[] Roles)
{
    public static AgendaIdentity Practitioner(Guid professionalId, Guid establishment) => new("kc-" + professionalId, professionalId, establishment, "practitioner");

    public static AgendaIdentity Secretary(Guid establishment) => new("kc-secretary", Guid.NewGuid(), establishment, "secretary");

    public static AgendaIdentity Admin(Guid establishment) => new("kc-admin", Guid.NewGuid(), establishment, "establishment_admin");

    public static AgendaIdentity Reception(Guid establishment) => new("kc-reception", Guid.NewGuid(), establishment, "reception");
}

/// <summary>Envoi de requêtes sous une identité de test.</summary>
public static class AgendaClientExtensions
{
    public static async Task<HttpResponseMessage> SendAsAsync(this HttpClient client, AgendaIdentity? identity, HttpMethod method, string url, object? body = null, bool idempotent = false)
    {
        using var request = new HttpRequestMessage(method, url);
        if (identity is not null)
        {
            request.Headers.Add("X-Test-Sub", identity.Subject);
            request.Headers.Add("X-Test-Roles", "professional");
            if (identity.ProfessionalId is { } professional)
                request.Headers.Add("X-Test-Professional", professional.ToString());
            request.Headers.Add("X-Test-Establishments", $"[{{\"id\":\"{identity.Establishment}\",\"roles\":[{string.Join(",", identity.Roles.Select(r => $"\"{r}\""))}]}}]");
            request.Headers.Add("X-Establishment-Id", identity.Establishment.ToString());
        }

        if (idempotent)
            request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        if (body is not null)
            request.Content = JsonContent.Create(body);

        return await client.SendAsync(request);
    }
}
