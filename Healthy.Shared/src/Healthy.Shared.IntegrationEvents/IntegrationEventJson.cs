using System.Text.Json;

namespace Healthy.Shared.IntegrationEvents;

/// <summary>
/// Options JSON communes aux producteurs (handlers d'événements de domaine, producteur de messages) et au consommateur.
/// Écriture en camelCase ; lecture insensible à la casse pour tolérer aussi des messages PascalCase (défaut 1.8, décision D9).
/// </summary>
public static class IntegrationEventJson
{
    /// <summary>Options de sérialisation partagées. Instance unique, figée (lecture seule) dès l'initialisation.</summary>
    public static readonly JsonSerializerOptions Options = CreateOptions();

    private static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true
        };
        options.MakeReadOnly(populateMissingResolver: true);
        return options;
    }
}
