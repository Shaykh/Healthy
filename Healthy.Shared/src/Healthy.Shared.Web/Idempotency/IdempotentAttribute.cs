using Microsoft.AspNetCore.Mvc.Filters;

namespace Healthy.Shared.Web.Idempotency;

/// <summary>
/// Marque une action d'écriture (création, paiement) comme idempotente : l'en-tête <c>Idempotency-Key</c> (UUID) devient obligatoire et un rejeu
/// de la même requête renvoie la même réponse sans second effet (D8). Le filtre est résolu par l'injection de dépendances
/// (voir <c>AddIdempotency</c>).
/// </summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class, AllowMultiple = false)]
public sealed class IdempotentAttribute : Attribute, IFilterFactory
{
    /// <inheritdoc />
    public bool IsReusable => true;

    /// <inheritdoc />
    public IFilterMetadata CreateInstance(IServiceProvider serviceProvider) =>
        (IFilterMetadata)serviceProvider.GetService(typeof(IdempotencyFilter))!
        ?? throw new InvalidOperationException("Idempotency is not registered: call services.AddIdempotency(configuration).");
}
