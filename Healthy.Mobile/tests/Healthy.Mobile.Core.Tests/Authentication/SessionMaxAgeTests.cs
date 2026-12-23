using Healthy.Mobile.Core.Authentication;
using Shouldly;

namespace Healthy.Mobile.Core.Tests.Authentication;

/// <summary>
/// <c>SessionPolicy</c> mutualisée entre Seneya (90 jours, jeton hors ligne) et Seneya Pro (session de 12 heures, sans jeton hors ligne, REV-11-004) :
/// seule la durée maximale change, la règle de décision est la même (D12, CT-15-021).
/// </summary>
public class SessionMaxAgeTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 22, 10, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan ProMaxAge = TimeSpan.FromHours(12);

    [Fact]
    public void Given_NoMaxAge_When_Deciding_Then_TheDefaultWindowStaysNinetyDays()
    {
        SessionPolicy.MaxAge.ShouldBe(TimeSpan.FromDays(90));
        SessionPolicy.Decide(new StoredSession("r", Now.AddDays(-89)), Now).ShouldBe(StartupDecision.Unlock);
        SessionPolicy.Decide(new StoredSession("r", Now.AddDays(-90)), Now).ShouldBe(StartupDecision.SessionExpired);
    }

    [Theory]
    [InlineData(0, StartupDecision.Unlock)]
    [InlineData(11, StartupDecision.Unlock)]
    [InlineData(12, StartupDecision.SessionExpired)]
    [InlineData(30, StartupDecision.SessionExpired)]
    public void Given_ProMaxAge_When_Deciding_Then_TheTwelveHourWindowApplies(int ageInHours, StartupDecision expected)
    {
        SessionPolicy.Decide(new StoredSession("r", Now.AddHours(-ageInHours)), Now, ProMaxAge).ShouldBe(expected);
    }

    [Fact]
    public void Given_NoSession_When_DecidingWithAMaxAge_Then_SignIn()
    {
        SessionPolicy.Decide(null, Now, ProMaxAge).ShouldBe(StartupDecision.SignIn);
        SessionPolicy.Decide(new StoredSession(" ", Now), Now, ProMaxAge).ShouldBe(StartupDecision.SignIn);
    }

    [Fact]
    public async Task Given_ProSessionOlderThanTwelveHours_When_Deciding_Then_ItIsExpiredAndCleared()
    {
        var store = new InMemoryTokenStore { Session = new StoredSession("r", Now.AddHours(-13)) };
        var service = new SessionService(new FakeAuthenticationService(), store, new FakeDeviceUnlock(), new FixedTimeProvider(Now), ProMaxAge);

        (await service.DecideAsync()).ShouldBe(StartupDecision.SessionExpired);

        store.Session.ShouldBeNull();
    }

    [Fact]
    public async Task Given_ProSessionOlderThanTwelveHours_When_Unlocking_Then_NoBiometricPromptAndOtpIsRequired()
    {
        var unlock = new FakeDeviceUnlock();
        var store = new InMemoryTokenStore { Session = new StoredSession("r", Now.AddHours(-13)) };
        var service = new SessionService(new FakeAuthenticationService(), store, unlock, new FixedTimeProvider(Now), ProMaxAge);

        (await service.UnlockAsync()).ShouldBe(UnlockResult.SessionExpired);

        unlock.Calls.ShouldBe(0);
    }

    [Fact]
    public async Task Given_PatientService_When_SessionIs20DaysOld_Then_StillUnlocks()
    {
        var store = new InMemoryTokenStore { Session = new StoredSession("r", Now.AddDays(-20)) };
        var service = new SessionService(new FakeAuthenticationService(), store, new FakeDeviceUnlock(), new FixedTimeProvider(Now));

        (await service.UnlockAsync()).ShouldBe(UnlockResult.Unlocked);
    }
}
