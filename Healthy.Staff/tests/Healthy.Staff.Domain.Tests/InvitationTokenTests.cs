using Shouldly;

namespace Healthy.Staff.Domain.Tests;

/// <summary>Jeton d'invitation : préfixe d'établissement (en clair), partie aléatoire hachée en SHA-256 et comparée en temps constant.</summary>
public sealed class InvitationTokenTests
{
    private static readonly Guid Establishment = Guid.Parse("11111111-1111-1111-1111-111111111111");

    [Fact]
    public void Given_GeneratedToken_When_Parsed_Then_EstablishmentAndSecretAreRecovered()
    {
        var token = InvitationToken.Generate(Establishment);

        InvitationToken.TryParse(token.Value, out var establishmentId, out var secret).ShouldBeTrue();

        establishmentId.ShouldBe(Establishment);
        InvitationToken.HashSecret(secret).ShouldBe(token.Hash);
        token.Hash.Length.ShouldBe(64);
        token.Value.ShouldStartWith(Establishment.ToString("N") + ".");
    }

    [Fact]
    public void Given_TwoTokens_When_Generated_Then_SecretsDiffer() =>
        InvitationToken.Generate(Establishment).Value.ShouldNotBe(InvitationToken.Generate(Establishment).Value);

    [Theory]
    [InlineData("")]
    [InlineData("nodot")]
    [InlineData("not-a-guid.secret")]
    [InlineData("11111111111111111111111111111111.")]
    public void Given_MalformedToken_When_Parsed_Then_False(string value) =>
        InvitationToken.TryParse(value, out _, out _).ShouldBeFalse();

    [Fact]
    public void Given_StoredHash_When_Matching_Then_ComparisonIsExact()
    {
        var token = InvitationToken.Generate(Establishment);
        InvitationToken.TryParse(token.Value, out _, out var secret);

        InvitationToken.Matches(token.Hash, secret).ShouldBeTrue();
        InvitationToken.Matches(token.Hash, secret + "x").ShouldBeFalse();
        InvitationToken.Matches(null, secret).ShouldBeFalse();
    }
}
