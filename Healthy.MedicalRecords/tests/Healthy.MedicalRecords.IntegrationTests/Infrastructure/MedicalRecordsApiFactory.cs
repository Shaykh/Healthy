using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Healthy.MedicalRecords.IntegrationTests.Infrastructure;

/// <summary>
/// Hôte de test du service MedicalRecords : démarre l'API réelle (consommateur RabbitMQ compris) sur la base PostgreSQL et le courtier des fixtures.
/// La base doit déjà être migrée (voir <see cref="MedicalRecordsScenario"/>) : le consommateur démarre avec l'hôte.
/// </summary>
/// <param name="postgresConnectionString">Chaîne de connexion de la base de test (<c>ConnectionStrings:DefaultConnection</c>).</param>
/// <param name="rabbitConnectionString">Chaîne de connexion <c>amqp://</c> du courtier de test (<c>ConnectionStrings:RabbitMQ</c>).</param>
/// <param name="exchange">Exchange unique du test (<c>RabbitMQ:ExchangeName</c>), jamais <c>healthy.exchange</c>.</param>
public sealed class MedicalRecordsApiFactory(string postgresConnectionString, string rabbitConnectionString, string exchange)
    : WebApplicationFactory<Program>
{
    /// <inheritdoc />
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:DefaultConnection", postgresConnectionString);
        builder.UseSetting("ConnectionStrings:RabbitMQ", rabbitConnectionString);
        builder.UseSetting("RabbitMQ:ExchangeName", exchange);
        builder.UseSetting("RateLimiting:Disabled", "true");
    }
}
