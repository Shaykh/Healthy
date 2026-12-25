using Healthy.Notification.Infrastructure.Persistence;
using Healthy.Shared.Testing.Web;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Healthy.Notification.IntegrationTests.Infrastructure;

/// <summary>
/// Hôte de test du service Notification : démarre l'API réelle (consommateur RabbitMQ compris) sur la base PostgreSQL et le courtier des fixtures.
/// Dérive de <see cref="ApiFactoryBase{TProgram, TDbContext}"/> (D7) : base migrée avant le démarrage, schéma d'authentification de test (en-tête <c>X-Test-Roles</c>).
/// Les e-mails et les SMS passent par les simulateurs en mémoire (<c>Email:Provider</c> et <c>Sms:Provider</c> = <c>Simulator</c>) et l'équipe de vérification a une adresse de test.
/// </summary>
/// <param name="postgresConnectionString">Chaîne de connexion de la base de test (<c>ConnectionStrings:DefaultConnection</c>).</param>
/// <param name="rabbitConnectionString">Chaîne de connexion <c>amqp://</c> du courtier de test (<c>ConnectionStrings:RabbitMQ</c>).</param>
/// <param name="exchange">Exchange unique du test (<c>RabbitMQ:ExchangeName</c>), jamais <c>healthy.exchange</c>.</param>
public class NotificationApiFactory(string postgresConnectionString, string rabbitConnectionString, string exchange, Action<IServiceCollection>? configureServices = null, string? migrationConnectionString = null)
    : ApiFactoryBase<Program, NotificationDbContext>(postgresConnectionString, rabbitConnectionString, exchange)
{
    /// <inheritdoc />
    protected override string MigrationConnectionString => migrationConnectionString ?? base.MigrationConnectionString;

    /// <inheritdoc />
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("Email:Provider", "Simulator");
        builder.UseSetting("Sms:Provider", "Simulator");
        builder.UseSetting("Notification:VerificationTeamEmail", "verification@seneya.test");
        builder.UseSetting("Notification:Delivery:Enabled", "false"); // la tâche périodique est pilotée par les tests (RunDueAsync)
        if (configureServices is not null)
            builder.ConfigureTestServices(configureServices);
    }
}
