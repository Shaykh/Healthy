namespace Healthy.E2E.Tests.Seed;

/// <summary>
/// Attente bornée d'un <b>état final complet</b> (cohérence à terme des projections) : la lecture est répétée jusqu'à ce que <em>toutes</em> les conditions
/// attendues soient vraies ensemble, sinon une <see cref="TimeoutException"/> au message explicite (attendu et dernier état observé) est levée.
/// L'horloge et l'attente sont injectables pour les tests unitaires.
/// </summary>
public static class SeedWait
{
    /// <summary>Délai borné par défaut des projections asynchrones.</summary>
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(90);

    /// <summary>Intervalle de relecture par défaut.</summary>
    public static readonly TimeSpan DefaultInterval = TimeSpan.FromSeconds(2);

    /// <summary>Relit <paramref name="read"/> jusqu'à ce que <paramref name="isFinal"/> soit vrai ; renvoie le dernier état lu.</summary>
    /// <param name="what">État final attendu, repris dans le message d'échec.</param>
    /// <param name="read">Lecture de l'état courant.</param>
    /// <param name="isFinal">Vrai quand l'état final complet est atteint.</param>
    /// <param name="describe">Rendu de l'état observé pour le message d'échec.</param>
    /// <param name="timeout">Délai borné (défaut : <see cref="DefaultTimeout"/>).</param>
    /// <param name="interval">Intervalle de relecture (défaut : <see cref="DefaultInterval"/>).</param>
    /// <param name="delay">Attente injectable (défaut : <see cref="Task.Delay(TimeSpan)"/>).</param>
    /// <param name="utcNow">Horloge injectable (défaut : <see cref="DateTime.UtcNow"/>).</param>
    public static async Task<T> UntilAsync<T>(
        string what,
        Func<Task<T>> read,
        Func<T, bool> isFinal,
        Func<T, string> describe,
        TimeSpan? timeout = null,
        TimeSpan? interval = null,
        Func<TimeSpan, Task>? delay = null,
        Func<DateTime>? utcNow = null)
    {
        var limit = timeout ?? DefaultTimeout;
        var step = interval ?? DefaultInterval;
        delay ??= span => Task.Delay(span);
        utcNow ??= () => DateTime.UtcNow;

        var deadline = utcNow() + limit;
        while (true)
        {
            var state = await read();
            if (isFinal(state))
                return state;

            if (utcNow() >= deadline)
                throw new TimeoutException($"Expected final state not reached within {limit.TotalSeconds:0} s: {what}. Last observed state: {describe(state)}.");

            await delay(step);
        }
    }
}
