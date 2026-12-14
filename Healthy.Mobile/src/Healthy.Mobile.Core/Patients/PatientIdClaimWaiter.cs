using Healthy.Mobile.Core.Authentication;

namespace Healthy.Mobile.Core.Patients;

/// <summary>
/// Après la création du profil, le claim <c>patient_id</c> est ajouté au compte de façon asynchrone (synchronisation Keycloak, D6) : le jeton d'accès
/// est rafraîchi jusqu'à le porter, dans la limite de <see cref="Timeout"/> (30 s).
/// </summary>
public sealed class PatientIdClaimWaiter
{
    /// <summary>Nom du claim attendu.</summary>
    public const string ClaimName = "patient_id";

    /// <summary>Durée maximale de l'attente.</summary>
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    /// <summary>Intervalle entre deux rafraîchissements.</summary>
    public static readonly TimeSpan Interval = TimeSpan.FromSeconds(2);

    private readonly IAccessTokenSource _source;
    private readonly TimeProvider _clock;
    private readonly Func<TimeSpan, CancellationToken, Task> _delay;

    /// <summary>Crée l'attente ; l'horloge et l'attente sont injectées pour les tests.</summary>
    public PatientIdClaimWaiter(IAccessTokenSource source, TimeProvider? clock = null, Func<TimeSpan, CancellationToken, Task>? delay = null)
    {
        _source = source;
        _clock = clock ?? TimeProvider.System;
        _delay = delay ?? Task.Delay;
    }

    /// <summary>Rafraîchit le jeton jusqu'à ce qu'il porte <c>patient_id</c> ; faux si le délai est dépassé.</summary>
    public async Task<bool> WaitAsync(CancellationToken cancellationToken = default)
    {
        var deadline = _clock.GetUtcNow() + Timeout;
        while (true)
        {
            await _source.RefreshAccessTokenAsync(_source.AccessToken, cancellationToken);
            if (JwtClaims.HasClaim(_source.AccessToken, ClaimName))
            {
                return true;
            }

            if (_clock.GetUtcNow() + Interval > deadline)
            {
                return false;
            }

            await _delay(Interval, cancellationToken);
        }
    }
}
