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

    [Fact]
    public void Given_ProfessionalOptions_Then_TheyMatchTheProMobileClientWithoutOfflineAccess()
    {
        var options = HealthyAuthOptions.ForProfessionals();

        options.ClientId.ShouldBe("healthy-pro-mobile");
        options.RedirectUri.ShouldBe("ci.healthy.seneya.pro://callback");
        options.Scope.Split(' ').ShouldBe(["openid"]);
        options.Scope.ShouldNotContain("offline_access");
        options.Authority.ShouldEndWith("/realms/professionals");
        options.Authority.ShouldNotEndWith("/");
    }

    [Fact]
    public void Given_ProfessionalSessions_Then_TheMaximumAgeIsTheTwelveHourRealmSession()
    {
        SessionPolicy.ProfessionalMaxAge.ShouldBe(TimeSpan.FromHours(12));
    }

    [Fact]
    public void Given_EachApplication_Then_TheSessionStorageKeyKeepsTheExistingSlotAndIsDistinct()
    {
        // Lot B : une seule implémentation de la connexion pour les deux applications ; la clé du magasin sécurisé reste celle de chaque application
        // (une session Patient déjà mémorisée n'est pas perdue à la mise à jour) et les deux sessions ne se mélangent pas.
        new HealthyAuthOptions().SessionStorageKey.ShouldBe("healthy.session");
        HealthyAuthOptions.ForProfessionals().SessionStorageKey.ShouldBe("healthy.pro.session");
    }
}
