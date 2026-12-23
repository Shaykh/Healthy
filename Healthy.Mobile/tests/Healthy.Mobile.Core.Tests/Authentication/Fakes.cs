using Healthy.Mobile.Core.Authentication;

namespace Healthy.Mobile.Core.Tests.Authentication;

/// <summary>Horloge fixe, avancée à la main par les tests.</summary>
internal sealed class FixedTimeProvider : TimeProvider
{
    private DateTimeOffset _now;

    public FixedTimeProvider(DateTimeOffset now)
    {
        _now = now;
    }

    public void Advance(TimeSpan delta) => _now += delta;

    public override DateTimeOffset GetUtcNow() => _now;
}

/// <summary>Stockage des jetons en mémoire.</summary>
internal sealed class InMemoryTokenStore : ISecureTokenStore
{
    public StoredSession? Session { get; set; }

    public int ClearCount { get; private set; }

    public Task<StoredSession?> LoadAsync(CancellationToken cancellationToken = default) => Task.FromResult(Session);

    public Task SaveAsync(StoredSession session, CancellationToken cancellationToken = default)
    {
        Session = session;
        return Task.CompletedTask;
    }

    public Task ClearAsync(CancellationToken cancellationToken = default)
    {
        Session = null;
        ClearCount++;
        return Task.CompletedTask;
    }
}

/// <summary>Service d'authentification contrôlé par les tests.</summary>
internal sealed class FakeAuthenticationService : IAuthenticationService
{
    public SignInResult NextSignIn { get; set; } = new(SignInStatus.Succeeded, new AuthTokens("access-1", "refresh-1"));

    public RefreshResult NextRefresh { get; set; } = new(RefreshStatus.Succeeded, new AuthTokens("access-2", "refresh-2"));

    public int SignInCalls { get; private set; }

    public string? RefreshedWith { get; set; }

    public string? SignedOutWith { get; private set; }

    public bool SignedOut { get; private set; }

    /// <summary>Exception levée par la révocation (déconnexion), le cas échéant.</summary>
    public Exception? SignOutException { get; set; }

    /// <summary>Exception levée par la connexion et le rafraîchissement (fournisseur d'identité injoignable), le cas échéant.</summary>
    public Exception? ProviderException { get; set; }

    public Task<SignInResult> SignInAsync(CancellationToken cancellationToken = default)
    {
        SignInCalls++;
        return ProviderException is null ? Task.FromResult(NextSignIn) : Task.FromException<SignInResult>(ProviderException);
    }

    public Task<RefreshResult> RefreshAsync(string refreshToken, CancellationToken cancellationToken = default)
    {
        RefreshedWith = refreshToken;
        return ProviderException is null ? Task.FromResult(NextRefresh) : Task.FromException<RefreshResult>(ProviderException);
    }

    public Task SignOutAsync(string? refreshToken, CancellationToken cancellationToken = default)
    {
        SignedOut = true;
        SignedOutWith = refreshToken;
        return SignOutException is null ? Task.CompletedTask : Task.FromException(SignOutException);
    }
}

/// <summary>Déverrouillage de l'appareil contrôlé par les tests.</summary>
internal sealed class FakeDeviceUnlock : IDeviceUnlock
{
    public UnlockOutcome Next { get; set; } = UnlockOutcome.Succeeded;

    public int Calls { get; private set; }

    public Task<UnlockOutcome> AuthenticateAsync(CancellationToken cancellationToken = default)
    {
        Calls++;
        return Task.FromResult(Next);
    }
}
