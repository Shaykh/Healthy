using Healthy.Mobile.Core.Authentication;
using Shouldly;

namespace Healthy.Mobile.Core.Tests.Authentication;

/// <summary>Rafraîchissement du jeton d'accès par <see cref="SessionService"/> (REV-11-008).</summary>
public class SessionRefreshTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 14, 10, 0, 0, TimeSpan.Zero);

    private readonly InMemoryTokenStore _store = new();
    private readonly FakeAuthenticationService _auth = new();

    private SessionService Create() => new(_auth, _store, new FakeDeviceUnlock(), new FixedTimeProvider(Now));

    [Fact]
    public async Task Given_StoredSession_When_RefreshingAccessToken_Then_NewTokensAdoptedAndStored()
    {
        _store.Session = new StoredSession("refresh-1", Now.AddDays(-1));
        var service = Create();

        (await service.RefreshAccessTokenAsync("stale")).ShouldBeTrue();

        service.AccessToken.ShouldBe("access-2");
        _store.Session.ShouldBe(new StoredSession("refresh-2", Now));
        _auth.RefreshedWith.ShouldBe("refresh-1");
    }

    [Fact]
    public async Task Given_TokenAlreadyReplaced_When_RefreshingStaleToken_Then_RefreshTokenNotConsumedAgain()
    {
        _store.Session = new StoredSession("refresh-1", Now);
        var service = Create();
        await service.RefreshAccessTokenAsync("stale");
        _auth.RefreshedWith = null;

        (await service.RefreshAccessTokenAsync("stale")).ShouldBeTrue();

        _auth.RefreshedWith.ShouldBeNull();
    }

    [Fact]
    public async Task Given_NoSession_When_RefreshingAccessToken_Then_False()
    {
        (await Create().RefreshAccessTokenAsync(null)).ShouldBeFalse();
    }

    [Fact]
    public async Task Given_RefusedRefresh_When_RefreshingAccessToken_Then_SessionClearedAndFalse()
    {
        _store.Session = new StoredSession("refresh-1", Now);
        _auth.NextRefresh = new RefreshResult(RefreshStatus.Refused);
        var service = Create();

        (await service.RefreshAccessTokenAsync("stale")).ShouldBeFalse();

        _store.Session.ShouldBeNull();
        service.AccessToken.ShouldBeNull();
        service.AccessTokenExpiresAt.ShouldBeNull();
    }

    [Fact]
    public async Task Given_UnavailableServer_When_RefreshingAccessToken_Then_SessionKeptAndFalse()
    {
        _store.Session = new StoredSession("refresh-1", Now);
        _auth.NextRefresh = new RefreshResult(RefreshStatus.Unavailable);

        (await Create().RefreshAccessTokenAsync("stale")).ShouldBeFalse();

        _store.Session.ShouldNotBeNull();
    }

    [Fact]
    public async Task Given_AccessTokenWithExp_When_SigningIn_Then_ExpiryExposed()
    {
        _auth.NextSignIn = new SignInResult(SignInStatus.Succeeded, new AuthTokens(JwtClaimsTests.Token("{\"exp\":1800000000}"), "r"));
        var service = Create();

        await service.SignInAsync();

        service.AccessTokenExpiresAt.ShouldBe(DateTimeOffset.FromUnixTimeSeconds(1800000000));
    }
}
