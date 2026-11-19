using System.Text.Json;

namespace Healthy.Shared.Testing.Messaging;

/// <summary>
/// Sérialisation des événements d'intégration au <b>format producteur</b> : celui que les gestionnaires
/// d'événements de domaine écrivent dans l'outbox (<c>JsonNamingPolicy.CamelCase</c>), puis que
/// <c>OutboxProcessorHostedService</c> republie tel quel via <c>PublishJsonAsync</c>.
/// </summary>
/// <remarks>
/// Les tests qui reproduisent le chemin de production (outbox, consommateur) doivent utiliser ce helper
/// plutôt que <c>JsonSerializer.Serialize</c> avec les options par défaut (PascalCase), faute de quoi ils masquent
/// le défaut 1.8 (le consumer host désérialise sans options, donc en tenant compte de la casse).
/// </remarks>
public static class IntegrationEventPayload
{
    private static readonly JsonSerializerOptions ProducerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    /// <summary>Sérialise <paramref name="integrationEvent"/> en JSON camelCase, comme les gestionnaires producteurs.</summary>
    /// <typeparam name="T">Type de l'événement d'intégration.</typeparam>
    public static string Serialize<T>(T integrationEvent) => JsonSerializer.Serialize(integrationEvent, ProducerOptions);
}
