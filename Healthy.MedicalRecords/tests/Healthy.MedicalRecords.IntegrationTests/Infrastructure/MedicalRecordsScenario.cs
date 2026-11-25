using Healthy.MedicalRecords.Infrastructure.Persistence;
using Healthy.Shared.Testing.Containers;
using Healthy.Shared.Testing.Messaging;
using Microsoft.Extensions.DependencyInjection;

namespace Healthy.MedicalRecords.IntegrationTests.Infrastructure;

/// <summary>
/// Scénario de test MedicalRecords : base migrée, exchange unique, API démarrée avec son consommateur, client RabbitMQ brut.
/// <see cref="RestartServiceAsync"/> simule un redémarrage du service sur la même base et le même courtier.
/// </summary>
public sealed class MedicalRecordsScenario : IAsyncDisposable
{
    /// <summary>File de consommation de <c>patient.created</c> (nom fixe dans <c>AddSubscription</c>).</summary>
    public const string PatientCreatedQueue = "medicalrecords.patient.created";

    private static readonly string[] ServiceQueues = [PatientCreatedQueue];
    private static readonly int[] RetryDelaysMilliseconds = [5000, 30000, 120000];

    private readonly string _rabbitConnectionString;
    private MedicalRecordsApiFactory? _factory;

    private MedicalRecordsScenario(
        string databaseConnectionString, string rabbitConnectionString, MessagingTestNames names,
        RabbitMqTestClient client, RabbitMqManagementClient management)
    {
        DatabaseConnectionString = databaseConnectionString;
        _rabbitConnectionString = rabbitConnectionString;
        Names = names;
        Client = client;
        Management = management;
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
    public static async Task<MedicalRecordsScenario> StartAsync(PostgreSqlFixture postgres, RabbitMqFixture rabbit)
    {
        var names = MessagingTestNames.Create();
        var databaseConnectionString = await postgres.CreateDatabaseAsync("medicalrecords_it");
        await PostgreSqlFixture.MigrateAsync<MedicalRecordDbContext>(databaseConnectionString, options => new MedicalRecordDbContext(options));

        var client = await RabbitMqTestClient.ConnectAsync(rabbit.ConnectionString);
        var management = new RabbitMqManagementClient(rabbit.ManagementUri, rabbit.ConnectionString);
        var scenario = new MedicalRecordsScenario(databaseConnectionString, rabbit.ConnectionString, names, client, management);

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
    public Task PublishAsync<T>(string routingKey, T integrationEvent, string messageId) =>
        Client.PublishRawAsync(Names.Exchange, routingKey, IntegrationEventPayload.Serialize(integrationEvent), messageId);

    /// <summary>Attend que la file ait acquitté <paramref name="expectedAcks"/> messages au total et soit vide (consommation terminée).</summary>
    public Task WaitForAcknowledgementAsync(string queue, long expectedAcks, TimeSpan timeout) =>
        Management.WaitForAcknowledgementAsync(queue, timeout, expectedAcks);

    /// <summary>Exécute <paramref name="work"/> avec un <see cref="MedicalRecordDbContext"/> du service en cours (portée dédiée).</summary>
    public async Task<T> WithDbAsync<T>(Func<MedicalRecordDbContext, Task<T>> work)
    {
        using var scope = _factory!.Services.CreateScope();
        return await work(scope.ServiceProvider.GetRequiredService<MedicalRecordDbContext>());
    }

    /// <summary>Exécute <paramref name="work"/> avec les services d'une portée dédiée du service en cours (par exemple pour résoudre le gestionnaire d'une commande).</summary>
    public async Task<T> WithScopeAsync<T>(Func<IServiceProvider, Task<T>> work)
    {
        using var scope = _factory!.Services.CreateScope();
        return await work(scope.ServiceProvider);
    }

    private void StartService()
    {
        _factory = new MedicalRecordsApiFactory(DatabaseConnectionString, _rabbitConnectionString, Names.Exchange);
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
