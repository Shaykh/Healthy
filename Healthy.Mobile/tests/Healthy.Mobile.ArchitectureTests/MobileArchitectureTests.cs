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
}
