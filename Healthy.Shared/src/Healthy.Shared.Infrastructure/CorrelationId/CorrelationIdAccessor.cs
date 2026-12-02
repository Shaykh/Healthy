using Healthy.Shared.Application.Logging;
using Microsoft.AspNetCore.Http;

namespace Healthy.Shared.Infrastructure.CorrelationId;

/// <summary>
/// Résout l'identifiant de corrélation depuis le contexte HTTP courant.
/// Implémente à la fois l'abstraction d'infrastructure et celle de journalisation de la couche Application.
/// </summary>
public sealed class CorrelationIdAccessor(IHttpContextAccessor httpContextAccessor) : ICorrelationIdAccessor, ICorrelationIdProvider
{
    /// <inheritdoc />
    public string? GetCorrelationId()
    {
        var context = httpContextAccessor.HttpContext;
        if (context?.Items.TryGetValue(CorrelationIdConstants.ItemsKey, out var value) == true && value is string id)
            return id;
        return null;
    }
}
