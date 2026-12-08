using Healthy.Mobile.Core.Authentication;
using Shouldly;

namespace Healthy.Mobile.Core.Tests.Authentication;

/// <summary>Valeurs par défaut de la connexion : celles du client Keycloak <c>healthy-patient-mobile</c> (docker/keycloak/realm-patients.json).</summary>
public class HealthyAuthOptionsTests
{
    [Fact]
    public void Given_DefaultOptions_Then_TheyMatchTheRealmClientOfThePatientApplication()
    {
        var options = new HealthyAuthOptions();

        HealthyAuthOptions.SectionName.ShouldBe("HealthyAuth");
        options.ClientId.ShouldBe("healthy-patient-mobile");
        options.RedirectUri.ShouldBe("ci.healthy.seneya.patient://callback");
        options.Scope.Split(' ').ShouldBe(["openid", "offline_access"]);
        options.Authority.ShouldEndWith("/realms/patients");
        options.Authority.ShouldNotEndWith("/");
    }
}
