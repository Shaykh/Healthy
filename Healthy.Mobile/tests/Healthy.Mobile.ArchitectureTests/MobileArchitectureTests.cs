using System.Text.RegularExpressions;
using System.Xml.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using Healthy.Mobile.Core.Api;
using NetArchTest.Rules;
using Shouldly;

namespace Healthy.Mobile.ArchitectureTests;

/// <summary>
/// Règles d'architecture de la solution mobile (D7). Les projets MAUI (UI, Patient, Pro) ciblent <c>net10.0-android</c> et ne peuvent pas être
/// chargés par un projet de test <c>net10.0</c> : leurs règles portent sur la lecture des <c>.csproj</c> et des sources, Core est analysé par NetArchTest.
/// </summary>
public class MobileArchitectureTests
{
    private static readonly System.Reflection.Assembly Core = typeof(ApiProblem).Assembly;

    private static string MobileRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Healthy.Mobile.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("Healthy.Mobile.slnx not found above the test assembly.");
    }

    private static string ProjectFile(string project) => Path.Combine(MobileRoot(), "src", project, $"{project}.csproj");

    /// <summary>Noms des projets référencés (<c>ProjectReference</c>) par un .csproj de la solution.</summary>
    internal static IReadOnlyList<string> ProjectReferences(string csprojPath) =>
        XDocument.Load(csprojPath).Descendants("ProjectReference")
            .Select(e => ProjectName((string?)e.Attribute("Include") ?? string.Empty))
            .ToList();

    /// <summary>
    /// Nom d'un projet à partir de l'attribut <c>Include</c> d'une <c>ProjectReference</c>. Les .csproj utilisent le séparateur Windows (<c>\</c>),
    /// que <see cref="Path"/> ne reconnaît pas sous Linux (CI) : il est normalisé avant l'extraction du nom.
    /// </summary>
    internal static string ProjectName(string include) =>
        Path.GetFileNameWithoutExtension(include.Replace('\\', '/'));

    [Theory]
    [InlineData(@"..\Healthy.Mobile.Core\Healthy.Mobile.Core.csproj")]
    [InlineData("../Healthy.Mobile.Core/Healthy.Mobile.Core.csproj")]
    public void Given_ProjectReferenceWithEitherSeparator_When_ExtractingTheName_Then_OnlyTheProjectName(string include)
    {
        ProjectName(include).ShouldBe("Healthy.Mobile.Core");
    }

    [Fact]
    public void Given_CoreAssembly_When_CheckingDependencies_Then_NoMauiNoApplicationProjectNoHealthyShared()
    {
        var result = Types.InAssembly(Core)
            .ShouldNot()
            .HaveDependencyOnAny("Microsoft.Maui", "Healthy.Mobile.UI", "Healthy.Mobile.Patient", "Healthy.Mobile.Pro", "Healthy.Shared")
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(string.Join(", ", result.FailingTypeNames ?? []));
    }

    [Fact]
    public void Given_CoreProject_When_ReadingItsReferences_Then_ItReferencesNoProject()
    {
        ProjectReferences(ProjectFile("Healthy.Mobile.Core")).ShouldBeEmpty();
    }

    [Theory]
    [InlineData("Healthy.Mobile.Patient", "Healthy.Mobile.Pro")]
    [InlineData("Healthy.Mobile.Pro", "Healthy.Mobile.Patient")]
    public void Given_ApplicationProject_When_ReadingItsReferences_Then_ItDoesNotReferenceTheOtherApplication(string application, string other)
    {
        ProjectReferences(ProjectFile(application)).ShouldNotContain(other);
    }

    [Theory]
    [InlineData("Healthy.Mobile.Patient")]
    [InlineData("Healthy.Mobile.Pro")]
    public void Given_ApplicationProject_When_ReadingItsReferences_Then_OnlyCoreAndUi(string application)
    {
        ProjectReferences(ProjectFile(application)).Order().ShouldBe(["Healthy.Mobile.Core", "Healthy.Mobile.UI"]);
    }

    [Fact]
    public void Given_UiProject_When_ReadingItsReferences_Then_OnlyCore()
    {
        ProjectReferences(ProjectFile("Healthy.Mobile.UI")).ShouldBe(["Healthy.Mobile.Core"]);
    }

    [Fact]
    public void Given_CoreViewModels_When_Checked_Then_TheyInheritObservableObject()
    {
        var all = Types.InAssembly(Core).That().HaveNameEndingWith("ViewModel");
        all.GetTypes().ShouldNotBeEmpty("the rule would verify nothing");

        var result = all.Should().Inherit(typeof(ObservableObject)).GetResult();

        result.IsSuccessful.ShouldBeTrue(string.Join(", ", result.FailingTypeNames ?? []));
    }

    [Theory]
    [InlineData("Healthy.Mobile.UI")]
    [InlineData("Healthy.Mobile.Patient")]
    [InlineData("Healthy.Mobile.Pro")]
    public void Given_MauiProjectSources_When_DeclaringAViewModel_Then_ItInheritsObservableObject(string project)
    {
        var directory = Path.GetDirectoryName(ProjectFile(project))!;
        var declaration = new Regex(@"\bclass\s+(?<name>\w+ViewModel)\b(?<bases>[^{;]*)", RegexOptions.Compiled);
        var violations = Directory.EnumerateFiles(directory, "*.cs", SearchOption.AllDirectories)
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
                        && !file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
            .SelectMany(file => declaration.Matches(File.ReadAllText(file)).Select(m => (file, m)))
            .Where(x => !x.m.Groups["bases"].Value.Contains("ObservableObject", StringComparison.Ordinal))
            .Select(x => $"{x.m.Groups["name"].Value} in {Path.GetFileName(x.file)}")
            .ToList();

        violations.ShouldBeEmpty();
    }

    [Fact]
    public void Given_CoreAssembly_When_CheckingDependencies_Then_NoOidcClientNoBiometricLibrary()
    {
        var result = Types.InAssembly(Core)
            .ShouldNot()
            .HaveDependencyOnAny("Duende", "Plugin.Maui")
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(string.Join(", ", result.FailingTypeNames ?? []));
    }

    [Fact]
    public void Given_Solution_When_ReadingTheAuthenticationLibraries_Then_OnlyTheSharedUiProjectEmbedsThem()
    {
        // Lot B (22/12/2026) : l'authentification (code avec PKCE, rafraîchissement, SecureStorage, biométrie) est écrite une seule fois, dans Healthy.Mobile.UI, bibliothèque MAUI
        // commune ; Core reste sans dépendance MAUI ni bibliothèque d'authentification (règle précédente) ; ni Patient ni Pro ne les référencent en direct.
        Packages("Healthy.Mobile.UI").ShouldContain("Duende.IdentityModel.OidcClient");
        Packages("Healthy.Mobile.UI").ShouldContain("Plugin.Maui.Biometric");
        foreach (var application in new[] { "Healthy.Mobile.Patient", "Healthy.Mobile.Pro" })
        {
            Packages(application).ShouldNotContain("Duende.IdentityModel.OidcClient", application);
            Packages(application).ShouldNotContain("Plugin.Maui.Biometric", application);
        }
    }

    [Theory]
    [InlineData("Healthy.Mobile.Patient")]
    [InlineData("Healthy.Mobile.Pro")]
    public void Given_ApplicationSources_When_Read_Then_TheyDoNotReimplementTheAuthentication(string application)
    {
        var directory = Path.Combine(MobileRoot(), "src", application);
        var forbidden = new[] { ": IAuthenticationService", ": ISecureTokenStore", ": IDeviceUnlock", "OidcClient(", "SecureStorage.Default", "WebAuthenticator.Default", "BiometricAuthenticationService" };
        var violations = Directory.EnumerateFiles(directory, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
            .SelectMany(f => forbidden.Where(token => File.ReadAllText(f).Contains(token, StringComparison.Ordinal)).Select(token => $"{Path.GetFileName(f)}: {token}"))
            .ToList();

        violations.ShouldBeEmpty("the authentication lives in Healthy.Mobile.UI");
        Directory.Exists(Path.Combine(directory, "Authentication")).ShouldBeFalse("no copy of the authentication in the application");
    }

    private static List<string> Packages(string project) =>
        XDocument.Load(ProjectFile(project)).Descendants("PackageReference").Select(e => (string?)e.Attribute("Include") ?? string.Empty).ToList();

    [Fact]
    public void Given_ProProject_When_ReadingItsPackages_Then_NoMap()
    {
        // D12 (itération 15) : Seneya Pro se connecte (client OIDC et biométrie fournis par Healthy.Mobile.UI, Lot B) ; la carte reste propre à l'application Patient.
        var packages = XDocument.Load(ProjectFile("Healthy.Mobile.Pro")).Descendants("PackageReference")
            .Select(e => (string?)e.Attribute("Include") ?? string.Empty)
            .ToList();

        packages.ShouldNotContain(p => p.StartsWith("Mapsui", StringComparison.Ordinal));
    }

    [Fact]
    public void Given_ProSources_When_Read_Then_TheApplicationIsReadOnlyAndAsksNoOfflineToken()
    {
        var directory = Path.Combine(MobileRoot(), "src", "Healthy.Mobile.Pro");
        var sources = Directory.EnumerateFiles(directory, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
            .Select(File.ReadAllText)
            .ToList();

        // Lecture seule (D12) : aucun appel d'écriture de l'agenda ni des plages dans l'application.
        sources.ShouldAllBe(s => !s.Contains("AvailabilityRules", StringComparison.Ordinal) && !s.Contains("Slots.Block", StringComparison.Ordinal));
        // Pas de jeton hors ligne (REV-11-004).
        sources.ShouldAllBe(s => !s.Contains("offline_access", StringComparison.Ordinal) || s.Contains("sans <c>offline_access</c>", StringComparison.Ordinal));
    }

    [Fact]
    public void Given_ProfessionalsRealm_When_ReadingTheMobileClient_Then_PublicPkceNoOfflineAccessAndAppSchemeRedirect()
    {
        // D12, CT-15-021 : le client existe depuis l'itération 11 ; on vérifie qu'il reste conforme dans l'export de développement et dans celui de la recette.
        foreach (var path in new[] { Path.Combine("docker", "keycloak"), Path.Combine("deploy", "k8s", "base", "keycloak") })
        {
            using var realm = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(MobileRoot(), "..", path, "realm-professionals.json")));
            var client = realm.RootElement.GetProperty("clients").EnumerateArray().Single(c => c.GetProperty("clientId").GetString() == "healthy-pro-mobile");

            client.GetProperty("publicClient").GetBoolean().ShouldBeTrue(path);
            client.GetProperty("standardFlowEnabled").GetBoolean().ShouldBeTrue(path);
            client.GetProperty("directAccessGrantsEnabled").GetBoolean().ShouldBeFalse(path);
            client.GetProperty("implicitFlowEnabled").GetBoolean().ShouldBeFalse(path);
            client.GetProperty("attributes").GetProperty("pkce.code.challenge.method").GetString().ShouldBe("S256", path);
            client.GetProperty("redirectUris").EnumerateArray().Select(u => u.GetString()).ShouldBe(["ci.healthy.seneya.pro://callback"], path);
            client.TryGetProperty("secret", out _).ShouldBeFalse(path);
            var scopes = client.GetProperty("defaultClientScopes").EnumerateArray().Concat(client.GetProperty("optionalClientScopes").EnumerateArray()).Select(s => s.GetString()).ToList();
            scopes.ShouldNotContain("offline_access", path);
            var mappers = client.GetProperty("protocolMappers").EnumerateArray().Select(m => m.GetProperty("name").GetString()).ToList();
            foreach (var expected in new[] { "healthy-api-audience", "establishments", "professional_id" })
            {
                mappers.ShouldContain(expected, path);
            }
        }
    }

    [Theory]
    [InlineData("Healthy.Mobile.Patient")]
    [InlineData("Healthy.Mobile.Pro")]
    public void Given_AndroidManifest_When_Read_Then_NoCleartextTrafficNorNetworkSecurityConfig(string application)
    {
        // REV-10-013, D14 : le manifeste commun à Debug et à Release n'autorise rien en clair.
        var manifest = File.ReadAllText(Path.Combine(MobileRoot(), "src", application, "Platforms", "Android", "AndroidManifest.xml"));

        manifest.ShouldNotContain("usesCleartextTraffic");
        manifest.ShouldNotContain("networkSecurityConfig");
    }

    [Theory]
    [InlineData("Healthy.Mobile.Patient")]
    [InlineData("Healthy.Mobile.Pro")]
    public void Given_ApplicationClass_When_Read_Then_NetworkSecurityConfigOnlyUnderDebug(string application)
    {
        var source = File.ReadAllText(Path.Combine(MobileRoot(), "src", application, "Platforms", "Android", "MainApplication.cs"));
        var lines = source.Split('\n').Select(l => l.Trim()).ToList();
        var debugStart = lines.IndexOf("#if DEBUG");
        var otherwise = lines.IndexOf("#else");
        var end = lines.IndexOf("#endif");

        debugStart.ShouldBeGreaterThanOrEqualTo(0, "MainApplication must guard the attribute with #if DEBUG");
        (debugStart < otherwise && otherwise < end).ShouldBeTrue("the Application attribute must have a Debug branch and a Release branch");
        lines.Where(l => l.Contains("NetworkSecurityConfig", StringComparison.Ordinal) && !l.StartsWith("///", StringComparison.Ordinal))
            .ShouldAllBe(l => lines.IndexOf(l) > debugStart && lines.IndexOf(l) < otherwise);
        lines.Where(l => l.Contains("NetworkSecurityConfig", StringComparison.Ordinal) && !l.StartsWith("///", StringComparison.Ordinal)).ShouldNotBeEmpty();
    }

    [Theory]
    [InlineData("Healthy.Mobile.Patient")]
    [InlineData("Healthy.Mobile.Pro")]
    public void Given_ApplicationProject_When_Read_Then_NetworkSecurityConfigIsADebugOnlyResourceLimitedToTheDevelopmentHosts(string application)
    {
        var project = XDocument.Load(ProjectFile(application));
        var resourceGroups = project.Descendants("ItemGroup")
            .Where(g => g.Elements("AndroidResource").Any(r => ((string?)r.Attribute("Include"))?.Contains("network_security_config", StringComparison.Ordinal) == true))
            .ToList();

        resourceGroups.Count.ShouldBe(1);
        ((string?)resourceGroups[0].Attribute("Condition")).ShouldNotBeNull().ShouldContain("'$(Configuration)' == 'Debug'");

        var config = XDocument.Load(Path.Combine(MobileRoot(), "src", application, "Platforms", "Android", "DebugOnly", "Resources", "xml", "network_security_config.xml"));
        config.Descendants("base-config").ShouldBeEmpty("cleartext must never be allowed by default");
        // Émulateur (10.0.2.2) et téléphone branché en USB (localhost, redirigé vers le poste par `adb reverse`), rien d'autre ni de sous-domaine.
        config.Descendants("domain").Select(d => d.Value).ShouldBe(["10.0.2.2", "localhost"]);
        config.Descendants("domain").ShouldAllBe(d => (string?)d.Attribute("includeSubdomains") == "false");
    }
}
