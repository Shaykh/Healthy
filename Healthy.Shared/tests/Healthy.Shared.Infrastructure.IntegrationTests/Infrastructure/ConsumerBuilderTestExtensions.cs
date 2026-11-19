using Healthy.Shared.Infrastructure.Messaging;

namespace Healthy.Shared.Infrastructure.IntegrationTests.Infrastructure;

/// <summary>
/// Aide transitoire des tests de l'itération 01 (Task 4).
/// </summary>
public static class ConsumerBuilderTestExtensions
{
    /// <summary>
    /// Règle les délais de retry (<c>WithRetryDelays</c>, livré par la Task 8) par réflexion : tant que la méthode n'existe pas,
    /// l'appel est sans effet, ce qui permet aux tests rouges de **compiler** avant le correctif et de s'exécuter contre
    /// le comportement actuel (retry immédiat). À remplacer par l'appel direct de <c>WithRetryDelays</c> à la Task 8.
    /// </summary>
    /// <param name="builder">Builder des abonnements.</param>
    /// <param name="delays">Délais des paliers de retry.</param>
    public static IntegrationEventConsumerBuilder WithRetryDelaysWhenAvailable(
        this IntegrationEventConsumerBuilder builder, params TimeSpan[] delays)
    {
        var method = typeof(IntegrationEventConsumerBuilder).GetMethod("WithRetryDelays", [typeof(TimeSpan[])]);
        method?.Invoke(builder, [delays]);
        return builder;
    }
}
