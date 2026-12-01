namespace Healthy.Shared.Infrastructure.CorrelationId;

/// <summary>
/// Constantes de propagation de l'identifiant de requête (de corrélation) entre la gateway et les services.
/// </summary>
public static class CorrelationIdConstants
{
    /// <summary>
    /// Nom de l'en-tête HTTP de l'identifiant de corrélation (entrant et sortant).
    /// </summary>
    public const string HeaderName = "X-Correlation-ID";

    /// <summary>
    /// Clé sous laquelle l'identifiant de corrélation est stocké dans <see cref="Microsoft.AspNetCore.Http.HttpContext.Items"/>.
    /// </summary>
    public const string ItemsKey = "CorrelationId";
}
