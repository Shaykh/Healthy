using Healthy.Appointment.Infrastructure.Persistence;
using Healthy.Shared.Testing.Containers;
using Healthy.Shared.Testing.Web;
using Microsoft.AspNetCore.Hosting;

namespace Healthy.Appointment.IntegrationTests.Infrastructure;

/// <summary>
/// Fabrique de l'API Appointment pour les tests d'API (itération 03, tâche 6) : base PostgreSQL migrée, authentification de test, <b>sans courtier</b>
/// (<c>rabbitConnectionString</c> vide) : l'outbox, le consommateur et la purge sont retirés de l'hôte.
/// </summary>
/// <param name="postgresConnectionString">Chaîne de connexion de la base de test.</param>
public sealed class AppointmentApiFactory(string postgresConnectionString)
    : ApiFactoryBase<Program, AppointmentDbContext>(postgresConnectionString, string.Empty, string.Empty)
{
    /// <inheritdoc />
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        // Ces tests n'utilisent pas le rôle système d'Appointment : la tâche horaire de recalcul des prochaines disponibilités (D8) ne doit pas tourner ici.
        builder.UseSetting("Agenda:NextAvailability:Enabled", "false");
    }
}

/// <summary>
/// Hôte de test jetable : base neuve, API démarrée et client HTTP authentifié par les rôles demandés (anonyme si aucun rôle).
/// </summary>
public sealed class AppointmentApiHost : IAsyncDisposable
{
    private readonly AppointmentApiFactory _factory;

    private AppointmentApiHost(AppointmentApiFactory factory, HttpClient client)
    {
        _factory = factory;
        Client = client;
    }

    /// <summary>Client HTTP de l'API (en-tête <c>X-Test-Roles</c> renseigné si des rôles ont été fournis).</summary>
    public HttpClient Client { get; }

    /// <summary>Crée une base neuve, démarre l'API et renvoie un client authentifié avec <paramref name="roles"/> (anonyme si vide).</summary>
    /// <param name="postgres">Fixture PostgreSQL de la collection.</param>
    /// <param name="roles">Rôles de l'utilisateur de test ; aucun = requêtes anonymes.</param>
    public static async Task<AppointmentApiHost> StartAsync(PostgreSqlFixture postgres, params string[] roles)
    {
        var connectionString = await postgres.CreateDatabaseAsync("appointment_api_it");
        var factory = new AppointmentApiFactory(connectionString);
        var client = factory.CreateClient();
        if (roles.Length > 0)
            client.WithRoles(roles);
        return new AppointmentApiHost(factory, client);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await _factory.DisposeAsync();
    }
}
