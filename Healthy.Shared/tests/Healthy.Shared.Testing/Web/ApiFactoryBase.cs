using Healthy.Shared.Infrastructure.Messaging;
using Healthy.Shared.Infrastructure.Outbox;
using Healthy.Shared.Testing.Containers;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Healthy.Shared.Testing.Web;

/// <summary>
/// Hôte de test d'une API de service (D7, itération 03) : démarre l'application réelle sur la base PostgreSQL de test.
/// </summary>
/// <typeparam name="TProgram">Classe <c>Program</c> du service (<c>public partial class Program</c>).</typeparam>
/// <typeparam name="TDbContext">DbContext du service, migré avant le premier démarrage de l'hôte.</typeparam>
/// <remarks>
/// <list type="bullet">
/// <item><description>Base migrée avant le démarrage : <see cref="MigrateDatabaseAsync"/> peut être appelée explicitement ; sinon la fabrique migre elle-même
/// juste avant la création du premier hôte (le consommateur et l'outbox démarrent avec l'hôte et lisent la base).</description></item>
/// <item><description>Authentification : le schéma <see cref="TestAuthenticationHandler"/> remplace tous les schémas par défaut, quelle que soit la branche
/// suivie par <c>AddKeycloakJwtAuthentication</c>, sauf si <see cref="UseTestAuthentication"/> vaut <c>false</c>.</description></item>
/// <item><description>Messagerie : sans chaîne RabbitMQ passée à la fabrique (les appsettings des services en contiennent toujours une), l'outbox, le consommateur et la purge des messages traités sont retirés de l'hôte.
/// Avec une chaîne RabbitMQ, l'exchange est obligatoire et unique (jamais <c>healthy.exchange</c>) : le constructeur lève une <see cref="ArgumentException"/> sinon.</description></item>
/// </list>
/// </remarks>
/// <param name="postgresConnectionString">Chaîne de connexion de la base de test (<c>ConnectionStrings:DefaultConnection</c>).</param>
/// <param name="rabbitConnectionString">Chaîne de connexion <c>amqp://</c> du courtier de test (<c>ConnectionStrings:RabbitMQ</c>), ou <c>null</c> si le service n'en a pas besoin.</param>
/// <param name="exchange">Exchange unique du test (<c>RabbitMQ:ExchangeName</c>, jamais <c>healthy.exchange</c>) ; obligatoire quand <paramref name="rabbitConnectionString"/> est renseignée.</param>
/// <exception cref="ArgumentException"><paramref name="rabbitConnectionString"/> est renseignée et <paramref name="exchange"/> est vide ou vaut <c>healthy.exchange</c>.</exception>
public abstract class ApiFactoryBase<TProgram, TDbContext>(
    string postgresConnectionString,
    string? rabbitConnectionString = null,
    string? exchange = null) : WebApplicationFactory<TProgram>
    where TProgram : class
    where TDbContext : DbContext
{
    private const string SharedExchangeName = "healthy.exchange";

    private static readonly Type[] MessagingHostedServices =
    [
        typeof(OutboxProcessorHostedService),
        typeof(RabbitMQIntegrationEventConsumerHost),
        typeof(ProcessedMessagePurgeHostedService)
    ];

    // Garde évaluée à la construction : un courtier sans exchange unique ferait publier et consommer l'API sur l'exchange partagé des appsettings.
    private readonly string? _exchange = ValidateExchange(rabbitConnectionString, exchange);

    private Lazy<Task>? _migration;

    /// <summary>
    /// <c>true</c> (défaut) : le schéma de test pilote l'authentification (rôles dans <c>X-Test-Roles</c>). <c>false</c> : le schéma n'est pas remplacé et
    /// l'API garde sa configuration réelle (mode Development, Keycloak...).
    /// </summary>
    protected virtual bool UseTestAuthentication => true;

    /// <summary>Environnement d'hébergement (<c>Development</c> par défaut) ; à surcharger pour les tests de démarrage (par exemple <c>Production</c>).</summary>
    protected virtual string HostEnvironmentName => Environments.Development;

    private static string? ValidateExchange(string? rabbitConnectionString, string? exchange)
    {
        if (!string.IsNullOrWhiteSpace(rabbitConnectionString)
            && (string.IsNullOrWhiteSpace(exchange) || string.Equals(exchange, SharedExchangeName, StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException(
                $"A unique exchange name (not '{SharedExchangeName}') is required when a RabbitMQ connection string is provided.",
                nameof(exchange));
        return exchange;
    }

    /// <summary>Applique les migrations EF Core réelles sur la base de test (idempotent, une seule exécution par fabrique).</summary>
    public Task MigrateDatabaseAsync() => (_migration ??= new Lazy<Task>(() => PostgreSqlFixture.MigrateAsync<TDbContext>(
        MigrationConnectionString,
        options => (TDbContext)Activator.CreateInstance(typeof(TDbContext), options)!,
        ConfigureNpgsql))).Value;

    /// <summary>Chaîne de connexion utilisée pour migrer la base : celle de l'API par défaut ; à surcharger pour migrer sous le rôle propriétaire (<c>healthy_migrator</c>) quand l'API tourne sous <c>healthy_app</c>.</summary>
    protected virtual string MigrationConnectionString => postgresConnectionString;

    /// <summary>Configuration du fournisseur Npgsql utilisée pour migrer la base de test (par exemple <c>UseNetTopologySuite()</c>) ; aucune par défaut.</summary>
    protected virtual Action<Npgsql.EntityFrameworkCore.PostgreSQL.Infrastructure.NpgsqlDbContextOptionsBuilder>? ConfigureNpgsql => null;

    /// <inheritdoc />
    protected override IHost CreateHost(IHostBuilder builder)
    {
        MigrateDatabaseAsync().GetAwaiter().GetResult();
        return base.CreateHost(builder);
    }

    /// <inheritdoc />
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(HostEnvironmentName);
        builder.UseSetting("ConnectionStrings:DefaultConnection", postgresConnectionString);
        if (!string.IsNullOrEmpty(rabbitConnectionString))
            builder.UseSetting("ConnectionStrings:RabbitMQ", rabbitConnectionString);
        if (!string.IsNullOrEmpty(_exchange))
            builder.UseSetting("RabbitMQ:ExchangeName", _exchange);
        builder.UseSetting("RateLimiting:Disabled", "true");

        var useTestAuthentication = UseTestAuthentication;
        builder.ConfigureTestServices(services =>
        {
            if (useTestAuthentication)
            {
                // Les options s'appliquent dans l'ordre d'enregistrement : ce bloc s'exécute après celui de l'application et impose le schéma de test.
                services.AddAuthentication(options =>
                    {
                        options.DefaultScheme = TestAuthenticationHandler.SchemeName;
                        options.DefaultAuthenticateScheme = TestAuthenticationHandler.SchemeName;
                        options.DefaultChallengeScheme = TestAuthenticationHandler.SchemeName;
                        options.DefaultForbidScheme = TestAuthenticationHandler.SchemeName;
                    })
                    .AddScheme<AuthenticationSchemeOptions, TestAuthenticationHandler>(TestAuthenticationHandler.SchemeName, _ => { });
            }

            // Ces services ne sont pas conditionnés par la configuration dans le code des services : sans courtier, on les retire explicitement.
            // Seule la chaîne passée à la fabrique décide (les appsettings des services en contiennent toujours une) : absente ou vide, on retire.
            if (string.IsNullOrWhiteSpace(rabbitConnectionString))
            {
                var toRemove = services
                    .Where(d => d.ServiceType == typeof(IHostedService)
                                && d.ImplementationType is not null
                                && MessagingHostedServices.Contains(d.ImplementationType))
                    .ToList();
                foreach (var descriptor in toRemove)
                    services.Remove(descriptor);
            }
        });
    }
}
