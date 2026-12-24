namespace Healthy.Mobile.Core.Authentication;

/// <summary>Issue d'un déverrouillage.</summary>
public enum UnlockResult
{
    /// <summary>Appareil déverrouillé et jeton rafraîchi : l'utilisateur est connecté sans OTP.</summary>
    Unlocked,

    /// <summary>L'utilisateur a refusé ou annulé la biométrie ; la session est conservée.</summary>
    Denied,

    /// <summary>L'appareil n'a ni biométrie ni verrouillage d'écran ; la session est conservée.</summary>
    NoDeviceLock,

    /// <summary>Session absente, de 90 jours ou plus, ou révoquée : un nouvel OTP est exigé (la session est effacée).</summary>
    SessionExpired,

    /// <summary>Serveur injoignable : la session est conservée pour un nouvel essai.</summary>
    Unavailable,
}

/// <summary>
/// Orchestre la session de l'application Patient (US-002) : décision au démarrage, connexion, déverrouillage, déconnexion.
/// Le jeton d'accès reste en mémoire ; seul le jeton de rafraîchissement est mémorisé, par <see cref="ISecureTokenStore"/>.
/// </summary>
public sealed class SessionService : IAccessTokenSource
{
    private readonly IAuthenticationService _authentication;
    private readonly ISecureTokenStore _store;
    private readonly IDeviceUnlock _deviceUnlock;
    private readonly TimeProvider _clock;
    private readonly TimeSpan _maxAge;
    private readonly SemaphoreSlim _refreshLock = new(1, 1);

    /// <summary>
    /// Crée le service ; l'horloge est injectée pour tester la fenêtre de session. <paramref name="maxAge"/> vaut
    /// <see cref="SessionPolicy.MaxAge"/> (90 jours) pour Seneya ; Seneya Pro passe 12 heures (session du realm, sans jeton hors ligne).
    /// </summary>
    public SessionService(IAuthenticationService authentication, ISecureTokenStore store, IDeviceUnlock deviceUnlock, TimeProvider? clock = null, TimeSpan? maxAge = null)
    {
        _maxAge = maxAge ?? SessionPolicy.MaxAge;
        _authentication = authentication;
        _store = store;
        _deviceUnlock = deviceUnlock;
        _clock = clock ?? TimeProvider.System;
    }

    /// <summary>
    /// Levé quand la session locale est effacée (déconnexion, session expirée ou révoquée) : l'application y branche l'effacement de ses données locales, par exemple le cache de l'agenda (REV-15-007).
    /// </summary>
    public event EventHandler? SessionCleared;

    /// <summary>Levé après une connexion interactive réussie (un autre compte a pu se connecter) : les données locales du compte précédent sont effacées.</summary>
    public event EventHandler? SessionStarted;

    /// <summary>
    /// Vrai après un déverrouillage réussi de l'appareil ou une connexion, jusqu'à l'effacement de la session : hors connexion, le jeton ne peut pas être
    /// rafraîchi, mais la personne s'est identifiée et peut consulter ses données en cache.
    /// </summary>
    public bool IsDeviceUnlocked { get; private set; }

    /// <inheritdoc />
    public string? AccessToken { get; private set; }

    /// <inheritdoc />
    public DateTimeOffset? AccessTokenExpiresAt { get; private set; }

    /// <inheritdoc />
    public async Task<bool> RefreshAccessTokenAsync(string? staleAccessToken, CancellationToken cancellationToken = default)
    {
        await _refreshLock.WaitAsync(cancellationToken);
        try
        {
            // Un appel concurrent a déjà remplacé le jeton : inutile de consommer le jeton de rafraîchissement une seconde fois.
            if (!string.IsNullOrEmpty(AccessToken) && AccessToken != staleAccessToken)
            {
                return true;
            }

            var session = await _store.LoadAsync(cancellationToken);
            if (session is null)
            {
                return false;
            }

            var refreshed = await TryRefreshAsync(session.RefreshToken, cancellationToken);
            switch (refreshed.Status)
            {
                case RefreshStatus.Succeeded when refreshed.Tokens is not null:
                    await Adopt(refreshed.Tokens, cancellationToken);
                    return true;
                case RefreshStatus.Refused:
                    AccessToken = null;
                    AccessTokenExpiresAt = null;
                    await ClearSessionAsync(cancellationToken);
                    return false;
                default:
                    return false;
            }
        }
        finally
        {
            _refreshLock.Release();
        }
    }

    /// <summary>Décision au démarrage ; une session de 90 jours ou plus est effacée.</summary>
    public async Task<StartupDecision> DecideAsync(CancellationToken cancellationToken = default)
    {
        var decision = SessionPolicy.Decide(await _store.LoadAsync(cancellationToken), _clock.GetUtcNow(), _maxAge);
        if (decision == StartupDecision.SessionExpired)
        {
            await ClearSessionAsync(cancellationToken);
        }

        return decision;
    }

    /// <summary>Connexion interactive (OTP SMS) ; en cas de succès, la session est mémorisée.</summary>
    public async Task<SignInStatus> SignInAsync(CancellationToken cancellationToken = default)
    {
        SignInResult result;
        try
        {
            result = await _authentication.SignInAsync(cancellationToken);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            // Fournisseur d'identité injoignable (document de découverte, réseau) : échec de connexion, jamais un plantage (ANO-15-013).
            return SignInStatus.Failed;
        }

        if (result.Status != SignInStatus.Succeeded || result.Tokens is null)
        {
            return result.Status == SignInStatus.Succeeded ? SignInStatus.Failed : result.Status;
        }

        await Adopt(result.Tokens, cancellationToken);
        IsDeviceUnlocked = true;
        SessionStarted?.Invoke(this, EventArgs.Empty);
        return SignInStatus.Succeeded;
    }

    /// <summary>
    /// Déverrouille par l'appareil puis rafraîchit le jeton, sans OTP. Un jeton refusé par le serveur (session révoquée) efface la session.
    /// La biométrie n'est demandée que si la session est encore dans sa fenêtre de 90 jours.
    /// </summary>
    public async Task<UnlockResult> UnlockAsync(CancellationToken cancellationToken = default)
    {
        var session = await _store.LoadAsync(cancellationToken);
        if (SessionPolicy.Decide(session, _clock.GetUtcNow(), _maxAge) != StartupDecision.Unlock)
        {
            await ClearSessionAsync(cancellationToken);
            return UnlockResult.SessionExpired;
        }

        switch (await _deviceUnlock.AuthenticateAsync(cancellationToken))
        {
            case UnlockOutcome.Denied:
                return UnlockResult.Denied;
            case UnlockOutcome.NotAvailable:
                return UnlockResult.NoDeviceLock;
        }

        IsDeviceUnlocked = true;
        var refreshed = await TryRefreshAsync(session!.RefreshToken, cancellationToken);
        switch (refreshed.Status)
        {
            case RefreshStatus.Succeeded when refreshed.Tokens is not null:
                await Adopt(refreshed.Tokens, cancellationToken);
                return UnlockResult.Unlocked;
            case RefreshStatus.Refused:
                AccessToken = null;
                AccessTokenExpiresAt = null;
                await ClearSessionAsync(cancellationToken);
                return UnlockResult.SessionExpired;
            default:
                return UnlockResult.Unavailable;
        }
    }

    /// <summary>
    /// Rafraîchit le jeton ; une exception du fournisseur d'identité (document de découverte injoignable, réseau coupé) vaut indisponibilité :
    /// la session est conservée pour un nouvel essai (ANO-15-013).
    /// </summary>
    private async Task<RefreshResult> TryRefreshAsync(string refreshToken, CancellationToken cancellationToken)
    {
        try
        {
            return await _authentication.RefreshAsync(refreshToken, cancellationToken);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return new RefreshResult(RefreshStatus.Unavailable);
        }
    }

    /// <summary>
    /// Déconnexion : effacement de la session locale et du jeton d'accès, puis révocation au mieux du jeton de rafraîchissement.
    /// Le jeton de 90 jours ne reste jamais dans le stockage sécurisé, quelle que soit l'erreur de la révocation (REV-11-007) ;
    /// seule l'annulation demandée par l'appelant est propagée.
    /// </summary>
    public async Task SignOutAsync(CancellationToken cancellationToken = default)
    {
        var session = await _store.LoadAsync(cancellationToken);
        AccessToken = null;
        AccessTokenExpiresAt = null;
        await ClearSessionAsync(cancellationToken);
        try
        {
            await _authentication.SignOutAsync(session?.RefreshToken, cancellationToken);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            // Révocation au mieux : le serveur expirera la session seul.
        }
    }

    private async Task Adopt(AuthTokens tokens, CancellationToken cancellationToken)
    {
        AccessToken = tokens.AccessToken;
        AccessTokenExpiresAt = JwtClaims.ExpiresAt(tokens.AccessToken);
        await _store.SaveAsync(new StoredSession(tokens.RefreshToken, _clock.GetUtcNow()), cancellationToken);
    }

    private async Task ClearSessionAsync(CancellationToken cancellationToken)
    {
        await _store.ClearAsync(cancellationToken);
        IsDeviceUnlocked = false;
        SessionCleared?.Invoke(this, EventArgs.Empty);
    }
}
