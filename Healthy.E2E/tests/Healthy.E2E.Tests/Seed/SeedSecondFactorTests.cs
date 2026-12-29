using Shouldly;
using Xunit;

namespace Healthy.E2E.Tests.Seed;

/// <summary>Arrêt clair du jeu quand un compte a enregistré un second facteur (sans pile).</summary>
public sealed class SeedSecondFactorTests
{
    [Fact]
    public async Task Given_AccountsWithAPasswordOnly_When_Checking_Then_NothingIsRaised()
    {
        await SeedSecondFactor.EnsureNoneAsync(["a@recette.seneya.local", "absent@recette.seneya.local"],
            email => Task.FromResult<IReadOnlyList<string>>(email.StartsWith('a') && !email.StartsWith("absent", StringComparison.Ordinal) ? ["password"] : []));
    }

    [Theory]
    [InlineData("otp")]
    [InlineData("webauthn-passwordless")]
    public async Task Given_AnAccountWithASecondFactor_When_Checking_Then_TheAccountAndTheRemedyAreNamed(string credential)
    {
        var error = await Should.ThrowAsync<InvalidOperationException>(() => SeedSecondFactor.EnsureNoneAsync(
            ["a@recette.seneya.local", "b@recette.seneya.local"],
            email => Task.FromResult<IReadOnlyList<string>>(email.StartsWith('b') ? ["password", credential] : ["password"])));

        error.Message.ShouldContain("b@recette.seneya.local");
        error.Message.ShouldNotContain("a@recette.seneya.local");
        error.Message.ShouldContain("Credentials");
    }
}
