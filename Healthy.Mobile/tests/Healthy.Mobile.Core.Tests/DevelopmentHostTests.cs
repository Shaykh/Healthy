using Healthy.Mobile.Core;
using Healthy.Mobile.Core.Api;
using Healthy.Mobile.Core.Authentication;
using Healthy.Mobile.Core.Directory;
using Shouldly;

namespace Healthy.Mobile.Core.Tests;

/// <summary>
/// Hôte de la pile de développement en Debug : l'émulateur par défaut (<c>10.0.2.2</c>), le poste vu par un téléphone branché en USB (<c>localhost</c>, <c>adb reverse</c>)
/// avec <c>-p:HealthyDevHost=localhost</c>. Les tests sont compilés sans cette propriété : ils fixent le choix par défaut.
/// </summary>
public sealed class DevelopmentHostTests
{
    [Fact]
    public void Given_ADefaultDebugBuild_When_Read_Then_TheHostIsTheEmulatorHost()
    {
        DevelopmentHost.Name.ShouldBe("10.0.2.2");
    }

#if DEBUG
    [Fact]
    public void Given_ADebugBuild_When_ReadingTheDefaultAddresses_Then_TheyAllUseTheDevelopmentHost()
    {
        HealthyApiOptions.DefaultBaseUrl.ShouldBe($"http://{DevelopmentHost.Name}:5160");
        HealthyAuthOptions.DefaultAuthority.ShouldBe($"http://{DevelopmentHost.Name}:8080/realms/patients");
        DirectoryOptions.DefaultPatientWebBaseUrl.ShouldBe($"http://{DevelopmentHost.Name}:4201");
    }
#endif
}
