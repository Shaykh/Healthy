using Healthy.MedicalRecords.Infrastructure.Persistence;
using Healthy.Shared.Testing.Web;

namespace Healthy.MedicalRecords.IntegrationTests.Infrastructure;

/// <summary>
/// Hôte de test du service MedicalRecords : démarre l'API réelle (consommateur RabbitMQ compris) sur la base PostgreSQL et le courtier des fixtures.
/// Dérive de <see cref="ApiFactoryBase{TProgram, TDbContext}"/> (D7) : base migrée avant le démarrage, schéma d'authentification de test (en-tête <c>X-Test-Roles</c>).
/// </summary>
/// <param name="postgresConnectionString">Chaîne de connexion de la base de test (<c>ConnectionStrings:DefaultConnection</c>).</param>
/// <param name="rabbitConnectionString">Chaîne de connexion <c>amqp://</c> du courtier de test (<c>ConnectionStrings:RabbitMQ</c>).</param>
/// <param name="exchange">Exchange unique du test (<c>RabbitMQ:ExchangeName</c>), jamais <c>healthy.exchange</c>.</param>
public class MedicalRecordsApiFactory(string postgresConnectionString, string rabbitConnectionString, string exchange)
    : ApiFactoryBase<Program, MedicalRecordDbContext>(postgresConnectionString, rabbitConnectionString, exchange);
