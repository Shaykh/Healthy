using Healthy.Notification.Infrastructure.Persistence;
using Healthy.Shared.Testing.Containers;
using Healthy.Shared.Testing.Messaging;
using Microsoft.Extensions.DependencyInjection;

namespace Healthy.Notification.IntegrationTests.Infrastructure;

/// <summary>
/// Scénario de test Notification : base migrée, exchange unique, API démarrée avec son consommateur, client RabbitMQ brut.
/// <see cref="RestartServiceAsync"/> simule un redémarrage du service sur la même base et le même courtier.
/// </summary>
public sealed class NotificationScenario : IAsyncDisposable
{
    /// <summary>Les files de consommation du service (deux historiques, onze e-mails (itération 12), quatre SMS (itération 13) et sept de rendez-vous (itération 16)) (noms fixes dans <c>AddSubscription</c>).</summary>
    public static readonly string[] ServiceQueues =
    [
        "notification.patient.created",
        "notification.billing.invoice.created",
        "notification.appointment.booked",
        "notification.appointment.cancelled.v2",
        "notification.appointment.rescheduled.v2",
        "notification.appointment.slot-released",
        "notification.appointment.expired",
        "notification.payment.failed",
        "notification.payment.refunded",
        "notification.directory.establishment-settings-changed",
        "notification.directory.site-changed",
        "notification.staff.professional-profile-changed",
        "notification.staff.professional-registered",
        "notification.staff.professional-submitted",
        "notification.staff.professional-verified",
        "notification.staff.professional-rejected",
        "notification.staff.professional-suspended",
        "notification.staff.membership-changed",
        "notification.staff.member-invited",
        "notification.directory.establishment-submitted",
        "notification.directory.establishment-verified",
        "notification.directory.establishment-rejected",
        "notification.directory.establishment-suspended",
        "notification.patient.registered",
        "notification.patient.phone-changed",
        "notification.patient.deletion-requested",
        "notification.patient.account-deleted"
    ];

    private static readonly int[] RetryDelaysMilliseconds = [200, 5000, 30000, 120000];

    private readonly string _rabbitConnectionString;
    private NotificationApiFactory? _factory;
    private string? _migrationConnectionString;
    private readonly Action<IServiceCollection>? _configureServices;

    private NotificationScenario(
        string databaseConnectionString, string rabbitConnectionString, MessagingTestNames names,
        RabbitMqTestClient client, RabbitMqManagementClient management, Action<IServiceCollection>? configureServices)
    {
        DatabaseConnectionString = databaseConnectionString;
        _rabbitConnectionString = rabbitConnectionString;
        Names = names;
        Client = client;
        Management = management;
        _configureServices = configureServices;
    }

    /// <summary>Noms uniques du test ; seul <see cref="MessagingTestNames.Exchange"/> est utilisé (les files du service sont fixes).</summary>
    public MessagingTestNames Names { get; }

    /// <summary>Client RabbitMQ brut (publication, inspection des files).</summary>
    public RabbitMqTestClient Client { get; }

    /// <summary>Client de l'API de management (compteurs d'acquittements).</summary>
    public RabbitMqManagementClient Management { get; }

    /// <summary>Chaîne de connexion de la base du test.</summary>
    public string DatabaseConnectionString { get; }

    /// <summary>File morte de la file <paramref name="queue"/>.</summary>
    public static string DeadLetterQueue(string queue) => $"{queue}.dlq";

    /// <summary>Crée la base, applique les migrations réelles, purge les files fixes du service puis démarre l'API.</summary>
    public static async Task<NotificationScenario> StartAsync(PostgreSqlFixture postgres, RabbitMqFixture rabbit, Action<IServiceCollection>? configureServices = null, bool useApplicationRole = false)
    {
        var names = MessagingTestNames.Create();
        var databaseConnectionString = await postgres.CreateDatabaseAsync("notification_it");
        await PostgreSqlFixture.MigrateAsync<NotificationDbContext>(
            useApplicationRole ? PostgreSqlFixture.ToMigratorConnectionString(databaseConnectionString) : databaseConnectionString, options => new NotificationDbContext(options));
        string? migrationConnectionString = null;
        if (useApplicationRole)
        {
            migrationConnectionString = PostgreSqlFixture.ToMigratorConnectionString(databaseConnectionString);
            databaseConnectionString = PostgreSqlFixture.ToAppConnectionString(databaseConnectionString); // RLS active, comme en service
        }

        var client = await RabbitMqTestClient.ConnectAsync(rabbit.ConnectionString);
        var management = new RabbitMqManagementClient(rabbit.ManagementUri, rabbit.ConnectionString);
        var scenario = new NotificationScenario(databaseConnectionString, rabbit.ConnectionString, names, client, management, configureServices) { _migrationConnectionString = migrationConnectionString };

        // Les files du service ont des noms fixes : on repart d'un courtier propre pour ne pas consommer le reliquat d'un autre test.
        await client.CleanupAsync(names.Exchange, AllServiceQueues());
        scenario.StartService();
        return scenario;
    }

    /// <summary>Arrête l'API puis la redémarre sur la même base et le même exchange (le consommateur se reconnecte aux mêmes files).</summary>
    public async Task RestartServiceAsync()
    {
        await StopServiceAsync();
        StartService();
    }

    /// <summary>Publie <paramref name="integrationEvent"/> au format producteur sur l'exchange de test avec le <c>MessageId</c> donné.</summary>
    public Task PublishAsync(string routingKey, object integrationEvent, string messageId) =>
        Client.PublishRawAsync(Names.Exchange, routingKey, IntegrationEventPayload.Serialize<object>(integrationEvent), messageId);

    /// <summary>Attend que la file ait acquitté <paramref name="expectedAcks"/> messages au total et soit vide (consommation terminée).</summary>
    public Task WaitForAcknowledgementAsync(string queue, long expectedAcks, TimeSpan timeout) =>
        Management.WaitForAcknowledgementAsync(queue, timeout, expectedAcks);

    /// <summary>Exécute <paramref name="work"/> avec un <see cref="NotificationDbContext"/> du service en cours (portée dédiée).</summary>
    public async Task<T> WithDbAsync<T>(Func<NotificationDbContext, Task<T>> work)
    {
        using var scope = _factory!.Services.CreateScope();
        return await work(scope.ServiceProvider.GetRequiredService<NotificationDbContext>());
    }

    /// <summary>
    /// Exécute <paramref name="work"/> avec les services d'une portée dédiée du service en cours (par exemple pour utiliser le repository réel).
    /// </summary>
    public async Task<T> WithScopeAsync<T>(Func<IServiceProvider, Task<T>> work)
    {
        using var scope = _factory!.Services.CreateScope();
        return await work(scope.ServiceProvider);
    }

    private void StartService()
    {
        _factory = new NotificationApiFactory(DatabaseConnectionString, _rabbitConnectionString, Names.Exchange, _configureServices, _migrationConnectionString);
        _ = _factory.Services; // Force le démarrage de l'hôte : le consommateur déclare l'exchange et les files avant la première publication.
    }

    private async Task StopServiceAsync()
    {
        if (_factory is null)
            return;
        await _factory.DisposeAsync();
        _factory = null;
    }

    private static string[] AllServiceQueues() =>
        ServiceQueues
            .SelectMany(queue => new[] { queue, DeadLetterQueue(queue) }
                .Concat(RetryDelaysMilliseconds.Select(delay => $"{queue}.retry.{delay}ms")))
            .ToArray();

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await StopServiceAsync();
        await Client.CleanupAsync(Names.Exchange, AllServiceQueues());
        Management.Dispose();
        await Client.DisposeAsync();
    }
}
