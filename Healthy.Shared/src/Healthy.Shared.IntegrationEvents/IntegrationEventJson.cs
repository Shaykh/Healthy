using System.Text.Json;

namespace Healthy.Shared.IntegrationEvents;

/// <summary>
/// Options JSON communes aux producteurs (gestionnaires d'événements de domaine, publisher) et au consommateur.
/// Écriture en camelCase ; lecture insensible à la casse pour tolérer aussi des messages PascalCase (défaut 1.8, décision D9).
/// </summary>
public static class IntegrationEventJson
{
    /// <summary>Options de sérialisation partagées. Instance unique, à ne pas modifier après usage.</summary>
    public static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };
}
