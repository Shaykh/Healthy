using Healthy.Mobile.Core.Authentication;
using Shouldly;

namespace Healthy.Mobile.Core.Tests.Authentication;

public class SessionServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 7, 10, 0, 0, TimeSpan.Zero);

    private readonly FixedTimeProvider _clock = new(Now);
    private readonly InMemoryTokenStore _store = new();
    private readonly FakeAuthenticationService _auth = new();
    private readonly FakeDeviceUnlock _unlock = new();

    private SessionService CreateService() => new(_auth, _store, _unlock, _clock);

    [Fact]
    public async Task Given_NoSession_When_Deciding_Then_SignInAndNothingCleared()
    {
        (await CreateService().DecideAsync()).ShouldBe(StartupDecision.SignIn);

        _store.ClearCount.ShouldBe(0);
    }

    [Fact]
    public async Task Given_ExpiredSession_When_Deciding_Then_SessionExpiredAndStoreCleared()
    {
        _store.Session = new StoredSession("old", Now.AddDays(-91));

        (await CreateService().DecideAsync()).ShouldBe(StartupDecision.SessionExpired);

        _store.Session.ShouldBeNull();
    }

    [Fact]
    public async Task Given_SuccessfulSignIn_When_SigningIn_Then_RefreshTokenStoredWithNowAndAccessTokenExposed()
    {
        var service = CreateService();

        (await service.SignInAsync()).ShouldBe(SignInStatus.Succeeded);

        _store.Session.ShouldBe(new StoredSession("refresh-1", Now));
        service.AccessToken.ShouldBe("access-1");
    }

    [Theory]
    [InlineData(SignInStatus.Cancelled)]
    [InlineData(SignInStatus.Failed)]
    public async Task Given_CancelledOrFailedSignIn_When_SigningIn_Then_NothingStored(SignInStatus status)
    {
        _auth.NextSignIn = new SignInResult(status);
        var service = CreateService();

        (await service.SignInAsync()).ShouldBe(status);

        _store.Session.ShouldBeNull();
        service.AccessToken.ShouldBeNull();
    }

    [Fact]
    public async Task Given_RecentSession_When_UnlockedByTheDevice_Then_TokenRefreshedWithoutOtpAndWindowSlides()
    {
        _store.Session = new StoredSession("refresh-1", Now.AddDays(-60));
        var service = CreateService();

        (await service.UnlockAsync()).ShouldBe(UnlockResult.Unlocked);

        _auth.RefreshedWith.ShouldBe("refresh-1");
        _auth.SignInCalls.ShouldBe(0);
        _store.Session.ShouldBe(new StoredSession("refresh-2", Now));
        service.AccessToken.ShouldBe("access-2");
    }

    [Fact]
    public async Task Given_DeviceUnlockDenied_When_Unlocking_Then_NoRefreshAndSessionKept()
    {
        _store.Session = new StoredSession("refresh-1", Now.AddDays(-1));
        _unlock.Next = UnlockOutcome.Denied;
        var service = CreateService();

        (await service.UnlockAsync()).ShouldBe(UnlockResult.Denied);

        _auth.RefreshedWith.ShouldBeNull();
        _store.Session.ShouldNotBeNull();
        service.AccessToken.ShouldBeNull();
    }

    [Fact]
    public async Task Given_NoDeviceLock_When_Unlocking_Then_NoRefreshAndSessionKept()
    {
        _store.Session = new StoredSession("refresh-1", Now.AddDays(-1));
        _unlock.Next = UnlockOutcome.NotAvailable;

        (await CreateService().UnlockAsync()).ShouldBe(UnlockResult.NoDeviceLock);

        _auth.RefreshedWith.ShouldBeNull();
        _store.Session.ShouldNotBeNull();
    }

    [Fact]
    public async Task Given_RevokedSession_When_RefreshRefused_Then_SessionClearedAndOtpRequired()
    {
        _store.Session = new StoredSession("refresh-1", Now.AddDays(-1));
        _auth.NextRefresh = new RefreshResult(RefreshStatus.Refused);
        var service = CreateService();

        (await service.UnlockAsync()).ShouldBe(UnlockResult.SessionExpired);

        _store.Session.ShouldBeNull();
        service.AccessToken.ShouldBeNull();
    }

    [Fact]
    public async Task Given_NetworkFailure_When_RefreshUnavailable_Then_SessionKeptForARetry()
    {
        _store.Session = new StoredSession("refresh-1", Now.AddDays(-1));
        _auth.NextRefresh = new RefreshResult(RefreshStatus.Unavailable);

        (await CreateService().UnlockAsync()).ShouldBe(UnlockResult.Unavailable);

        _store.Session.ShouldBe(new StoredSession("refresh-1", Now.AddDays(-1)));
    }

    /// <summary>
    /// ANO-15-013 : la bibliothèque OIDC lève une exception quand le document de découverte est injoignable (Keycloak arrêté, pas de réseau) ;
    /// le déverrouillage la traite comme une indisponibilité, sans planter et sans effacer la session.
    /// </summary>
    [Fact]
    public async Task Given_TheIdentityProviderIsUnreachable_When_Unlocking_Then_UnavailableAndSessionKept()
    {
        _store.Session = new StoredSession("refresh-1", Now.AddDays(-1));
        _auth.ProviderException = new InvalidOperationException("Error loading discovery document");

        (await CreateService().UnlockAsync()).ShouldBe(UnlockResult.Unavailable);

        _store.Session.ShouldBe(new StoredSession("refresh-1", Now.AddDays(-1)));
    }

    [Fact]
    public async Task Given_TheIdentityProviderIsUnreachable_When_RefreshingTheAccessToken_Then_FalseAndSessionKept()
    {
        _store.Session = new StoredSession("refresh-1", Now.AddDays(-1));
        _auth.ProviderException = new HttpRequestException("Connection refused");

        (await CreateService().RefreshAccessTokenAsync(null)).ShouldBeFalse();

        _store.Session.ShouldNotBeNull();
    }

    [Fact]
    public async Task Given_TheIdentityProviderIsUnreachable_When_SigningIn_Then_Failed()
    {
        _auth.ProviderException = new InvalidOperationException("Error loading discovery document");

        (await CreateService().SignInAsync()).ShouldBe(SignInStatus.Failed);
    }

    [Fact]
    public async Task Given_SessionExpiredBetweenDecisionAndUnlock_When_Unlocking_Then_SessionExpiredWithoutAskingTheDevice()
    {
        _store.Session = new StoredSession("refresh-1", Now.AddDays(-89));
        var service = CreateService();
        _clock.Advance(TimeSpan.FromDays(2));

        (await service.UnlockAsync()).ShouldBe(UnlockResult.SessionExpired);

        _unlock.Calls.ShouldBe(0);
        _store.Session.ShouldBeNull();
    }

    [Fact]
    public async Task Given_NoStoredSession_When_Unlocking_Then_SessionExpired()
    {
        (await CreateService().UnlockAsync()).ShouldBe(UnlockResult.SessionExpired);

        _unlock.Calls.ShouldBe(0);
    }

    [Fact]
    public async Task Given_SignedInSession_When_SigningOut_Then_TokenRevokedStoreClearedAndAccessTokenForgotten()
    {
        var service = CreateService();
        await service.SignInAsync();

        await service.SignOutAsync();

        _auth.SignedOutWith.ShouldBe("refresh-1");
        _store.Session.ShouldBeNull();
        service.AccessToken.ShouldBeNull();
    }

    /// <summary>REV-11-007 : un échec de la révocation (délai dépassé, autre erreur) n'empêche pas l'effacement de la session locale.</summary>
    [Theory]
    [InlineData(typeof(TaskCanceledException))]
    [InlineData(typeof(UriFormatException))]
    public async Task Given_RevocationThrows_When_SigningOut_Then_StoreClearedAndAccessTokenForgotten(Type exceptionType)
    {
        var service = CreateService();
        await service.SignInAsync();
        _auth.SignOutException = (Exception)Activator.CreateInstance(exceptionType)!;

        await service.SignOutAsync();

        _store.Session.ShouldBeNull();
        service.AccessToken.ShouldBeNull();
    }

    [Fact]
    public async Task Given_ExpiredOrRevokedOrClosedSession_When_Cleared_Then_SessionClearedIsRaised()
    {
        var raised = 0;

        _store.Session = new StoredSession("old", Now.AddDays(-91));
        var expired = CreateService();
        expired.SessionCleared += (_, _) => raised++;
        await expired.DecideAsync();
        raised.ShouldBe(1);

        _store.Session = new StoredSession("refresh-1", Now.AddDays(-1));
        _auth.NextRefresh = new RefreshResult(RefreshStatus.Refused);
        var revoked = CreateService();
        revoked.SessionCleared += (_, _) => raised++;
        await revoked.UnlockAsync();
        raised.ShouldBe(2);

        _store.Session = new StoredSession("refresh-2", Now.AddDays(-1));
        var closed = CreateService();
        closed.SessionCleared += (_, _) => raised++;
        await closed.SignOutAsync();
        raised.ShouldBe(3);
    }

    [Fact]
    public async Task Given_AValidSession_When_Deciding_Then_SessionClearedIsNotRaised()
    {
        _store.Session = new StoredSession("refresh-1", Now.AddHours(-1));
        var service = CreateService();
        var raised = false;
        service.SessionCleared += (_, _) => raised = true;

        await service.DecideAsync();

        raised.ShouldBeFalse();
    }
}
