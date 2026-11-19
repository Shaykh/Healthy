using Healthy.Shared.Infrastructure.Outbox;
using Healthy.Shared.Testing.Messaging;
using Healthy.Shared.IntegrationEvents.Patient;
using Microsoft.EntityFrameworkCore;

namespace Healthy.Shared.Infrastructure.IntegrationTests.Infrastructure;

/// <summary>Préparation de bases et de lignes d'outbox pour les tests d'intégration de l'outbox.</summary>
public static class OutboxTestData
{
    /// <summary>Options EF Core (Npgsql) pour <see cref="TestMessagingDbContext"/>.</summary>
    public static DbContextOptions<TestMessagingDbContext> Options(string connectionString) =>
        new DbContextOptionsBuilder<TestMessagingDbContext>().UseNpgsql(connectionString).Options;

    /// <summary>Crée le schéma (<c>EnsureCreatedAsync</c>) de la base indiquée.</summary>
    public static async Task EnsureSchemaAsync(string connectionString)
    {
        await using var context = new TestMessagingDbContext(Options(connectionString));
        await context.Database.EnsureCreatedAsync();
    }

    /// <summary>
    /// Insère <paramref name="count"/> lignes d'outbox en attente, vers l'exchange et la clé de routage de <paramref name="names"/>.
    /// Les dates de création sont strictement croissantes (ordre de lecture déterministe). Renvoie les identifiants des lignes.
    /// </summary>
    /// <param name="connectionString">Base PostgreSQL contenant l'outbox.</param>
    /// <param name="names">Noms RabbitMQ uniques du test.</param>
    /// <param name="count">Nombre de lignes à insérer.</param>
    /// <param name="traceParent">En-tête W3C <c>traceparent</c> optionnel posé sur chaque ligne (propagation de trace).</param>
    public static async Task<IReadOnlyList<Guid>> SeedAsync(string connectionString, MessagingTestNames names, int count, string? traceParent = null)
    {
        var start = DateTime.UtcNow.AddMinutes(-5);
        var ids = new List<Guid>(count);
        await using var context = new TestMessagingDbContext(Options(connectionString));
        for (var i = 0; i < count; i++)
        {
            var id = Guid.NewGuid();
            ids.Add(id);
            context.OutboxMessages.Add(new OutboxMessage
            {
                Id = id,
                Exchange = names.Exchange,
                RoutingKey = names.RoutingKey,
                EventTypeName = typeof(PatientCreatedIntegrationEvent).FullName!,
                PayloadJson = IntegrationEventPayload.Serialize(new PatientCreatedIntegrationEvent { PatientId = Guid.NewGuid(), FirstName = "Ada" }),
                CreatedAtUtc = start.AddMilliseconds(i),
                TraceParent = traceParent
            });
        }

        await context.SaveChangesAsync();
        return ids;
    }
}
