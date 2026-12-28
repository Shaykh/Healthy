using System.Text;
using System.Text.Json;
using Shouldly;
using Xunit;

namespace Healthy.E2E.Tests.Seed;

/// <summary>Renouvellement des jetons du Seed : horloge simulée, sans pile.</summary>
public sealed class SeedTokensTests
{
    private DateTimeOffset _now = new(2026, 12, 24, 10, 0, 0, TimeSpan.Zero);
    private int _issued;

    /// <summary>JWT non signé portant <c>iat</c> et <c>exp</c> ; l'horloge de l'émetteur peut être décalée de celle du poste.</summary>
    private IssuedToken Issue(TimeSpan? issuerSkew = null, string? refreshToken = null)
    {
        var issuedAt = _now + (issuerSkew ?? TimeSpan.Zero);
        var payload = JsonSerializer.Serialize(new { iat = issuedAt.ToUnixTimeSeconds(), exp = issuedAt.AddSeconds(300).ToUnixTimeSeconds(), jti = ++_issued });
        var encoded = Convert.ToBase64String(Encoding.UTF8.GetBytes(payload)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        return new IssuedToken($"e30.{encoded}.signature", refreshToken);
    }

    [Fact]
    public async Task Given_ATokenFarFromItsExpiry_When_UsingIt_Then_ItIsNotRenewed()
    {
        var tokens = new SeedTokens(() => _now);
        var renewals = 0;
        var token = tokens.Track(Issue(), _ => { renewals++; return Task.FromResult(Issue()); });

        _now = _now.AddMinutes(3);

        (await tokens.CurrentAsync(token)).ShouldBe(token);
        renewals.ShouldBe(0);
    }

    [Fact]
    public async Task Given_ATokenAboutToExpire_When_UsingTheFirstValueHeldForTheWholeRun_Then_AFreshOneIsReturnedEachTime()
    {
        var tokens = new SeedTokens(() => _now);
        var renewals = 0;
        var first = tokens.Track(Issue(), _ => { renewals++; return Task.FromResult(Issue()); });

        // Une minute avant l'expiration : renouvelé, avant tout 401.
        _now = _now.AddSeconds(240);
        var second = await tokens.CurrentAsync(first);
        second.ShouldNotBe(first);
        (await tokens.CurrentAsync(first)).ShouldBe(second);
        (await tokens.CurrentAsync(second)).ShouldBe(second);
        renewals.ShouldBe(1);

        // Un Seed de dix minutes : la valeur gardée depuis le début reste utilisable.
        _now = _now.AddMinutes(6);
        var third = await tokens.CurrentAsync(first);
        third.ShouldNotBe(second);
        (await tokens.CurrentAsync(second)).ShouldBe(third);
        renewals.ShouldBe(2);
    }

    [Fact]
    public async Task Given_APatientSession_When_Renewing_Then_TheLatestRefreshTokenIsPresented()
    {
        var tokens = new SeedTokens(() => _now);
        var presented = new List<string?>();
        var first = tokens.Track(Issue(refreshToken: "refresh-1"), current =>
        {
            presented.Add(current.RefreshToken);
            return Task.FromResult(Issue(refreshToken: "refresh-" + (presented.Count + 1)));
        });

        foreach (var _ in Enumerable.Range(0, 2))
        {
            _now = _now.AddMinutes(5);
            await tokens.CurrentAsync(first);
        }

        presented.ShouldBe(["refresh-1", "refresh-2"]);
    }

    [Fact]
    public async Task Given_AnIssuerClockBehindTheHost_When_UsingAFreshToken_Then_ItsLifetimeIsCountedFromItsReception()
    {
        var tokens = new SeedTokens(() => _now);
        var renewals = 0;
        var token = tokens.Track(Issue(issuerSkew: TimeSpan.FromHours(-1)), _ => { renewals++; return Task.FromResult(Issue()); });

        (await tokens.CurrentAsync(token)).ShouldBe(token);
        renewals.ShouldBe(0);
    }

    [Fact]
    public async Task Given_AnUnknownToken_When_UsingIt_Then_ItIsSentUnchanged()
    {
        var tokens = new SeedTokens(() => _now);

        (await tokens.CurrentAsync("not-a-tracked-token")).ShouldBe("not-a-tracked-token");
    }
}
