using Healthy.Mobile.Core.Authentication;
using Shouldly;

namespace Healthy.Mobile.Core.Tests.Authentication;

/// <summary>Règle de décision au démarrage : connexion, déverrouillage ou OTP (CT-11-005 et CT-11-006, US-002).</summary>
public class SessionPolicyTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 7, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Given_NoStoredSession_When_Deciding_Then_SignIn()
    {
        SessionPolicy.Decide(null, Now).ShouldBe(StartupDecision.SignIn);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(30)]
    [InlineData(89)]
    public void Given_RefreshTokenYoungerThan90Days_When_Deciding_Then_Unlock(int ageInDays)
    {
        var session = new StoredSession("refresh", Now.AddDays(-ageInDays));

        SessionPolicy.Decide(session, Now).ShouldBe(StartupDecision.Unlock);
    }

    [Theory]
    [InlineData(90)]
    [InlineData(91)]
    [InlineData(400)]
    public void Given_RefreshTokenOf90DaysOrMore_When_Deciding_Then_SessionExpiredWithOtp(int ageInDays)
    {
        var session = new StoredSession("refresh", Now.AddDays(-ageInDays));

        SessionPolicy.Decide(session, Now).ShouldBe(StartupDecision.SessionExpired);
    }

    [Fact]
    public void Given_ExactlyUnderTheLimit_When_Deciding_Then_Unlock()
    {
        var session = new StoredSession("refresh", Now - SessionPolicy.MaxAge + TimeSpan.FromSeconds(1));

        SessionPolicy.Decide(session, Now).ShouldBe(StartupDecision.Unlock);
    }

    [Fact]
    public void Given_BlankRefreshToken_When_Deciding_Then_SignIn()
    {
        SessionPolicy.Decide(new StoredSession(" ", Now), Now).ShouldBe(StartupDecision.SignIn);
    }
}
