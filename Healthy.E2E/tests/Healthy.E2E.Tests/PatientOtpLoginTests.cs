using Shouldly;
using Xunit;

namespace Healthy.E2E.Tests;

/// <summary>Adresse de retour du flux de connexion patient : réglable pour un realm qui refuse celle du développement (recette). Sans pile.</summary>
public sealed class PatientOtpLoginTests
{
    [Fact]
    public void Given_NoSetting_When_ResolvingTheRedirectUri_Then_TheDevelopmentAddressIsUsed() =>
        PatientOtpLogin.ResolveRedirectUri(_ => null).ShouldBe("http://localhost:4201/callback");

    [Fact]
    public void Given_AConfiguredAddress_When_ResolvingTheRedirectUri_Then_ItReplacesTheDevelopmentAddress() =>
        PatientOtpLogin.ResolveRedirectUri(name => name == "E2E__PatientRedirectUri" ? "https://patient.example.test/callback" : null)
            .ShouldBe("https://patient.example.test/callback");
}
