namespace Healthy.Shared.Testing;

/// <summary>
/// Attente active bornée, pour remplacer les délais fixes (<c>Task.Delay</c>) dans les tests asynchrones.
/// </summary>
public static class Eventually
{
    /// <summary>
    /// Évalue <paramref name="condition"/> à intervalle régulier jusqu'à ce qu'elle renvoie <c>true</c>.
    /// </summary>
    /// <param name="condition">Condition asynchrone à satisfaire.</param>
    /// <param name="timeout">Durée maximale d'attente.</param>
    /// <param name="pollInterval">Intervalle entre deux évaluations (100 ms par défaut).</param>
    /// <exception cref="TimeoutException">La condition n'est pas satisfaite dans le délai imparti.</exception>
    public static async Task AssertAsync(Func<Task<bool>> condition, TimeSpan timeout, TimeSpan? pollInterval = null)
    {
        var interval = pollInterval ?? TimeSpan.FromMilliseconds(100);
        var deadline = DateTime.UtcNow + timeout;
        while (true)
        {
            if (await condition())
                return;
            if (DateTime.UtcNow >= deadline)
                throw new TimeoutException($"Condition not satisfied within {timeout}.");
            await Task.Delay(interval);
        }
    }
}
