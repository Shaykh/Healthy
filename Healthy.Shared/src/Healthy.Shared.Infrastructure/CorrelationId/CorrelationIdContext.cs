namespace Healthy.Shared.Infrastructure.CorrelationId;

/// <summary>
/// Porteur d'identifiant de corrélation hors requête HTTP (REV-09-006) : le consommateur d'événements y pose la corrélation du message reçu pour
/// que les événements produits par son gestionnaire la reprennent. Isolé par flux asynchrone (<see cref="AsyncLocal{T}"/>) ; lu par
/// <see cref="CorrelationIdAccessor"/> en l'absence de contexte HTTP.
/// </summary>
public static class CorrelationIdContext
{
    private static readonly AsyncLocal<string?> Current = new();

    /// <summary>Corrélation du traitement en cours, ou <see langword="null"/> si aucune n'a été posée.</summary>
    public static string? CurrentCorrelationId => Current.Value;

    /// <summary>
    /// Pose <paramref name="correlationId"/> jusqu'à la libération de l'objet retourné, qui restaure la valeur précédente.
    /// Une valeur vide est ignorée (le contexte précédent reste en vigueur).
    /// </summary>
    /// <param name="correlationId">Corrélation de l'événement consommé, ou <see langword="null"/> s'il n'en porte pas.</param>
    public static IDisposable Use(string? correlationId)
    {
        var previous = Current.Value;
        if (!string.IsNullOrWhiteSpace(correlationId))
            Current.Value = correlationId;
        return new Restore(previous);
    }

    private sealed class Restore(string? previous) : IDisposable
    {
        private bool _disposed;

        public void Dispose()
        {
            if (_disposed)
                return;
            _disposed = true;
            Current.Value = previous;
        }
    }
}
