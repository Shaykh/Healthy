using System.Text.RegularExpressions;
using System.Xml.Linq;
using Shouldly;

namespace Healthy.Mobile.ArchitectureTests;

/// <summary>
/// Garde-fous du XAML qui n'échouent qu'à l'exécution (ANO-11-001). En Debug, MAUI interprète le XAML à l'exécution (<c>MauiXamlInflator=Runtime</c>) :
/// une source de dictionnaire introuvable ou un style appliqué à un contrôle d'un autre type lève une exception au démarrage de l'application,
/// alors que le build passe. Ces règles lisent les sources XAML (les projets MAUI ne sont pas chargeables par un projet <c>net10.0</c>).
/// </summary>
public class MauiXamlRuntimeTests
{
    private static readonly XNamespace Maui = "http://schemas.microsoft.com/dotnet/2021/maui";
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2009/xaml";
    private static readonly Regex StaticResourceStyle = new(@"^\{StaticResource\s+(?<key>[A-Za-z0-9_]+)\}$", RegexOptions.Compiled);

    private static string RepoRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Healthy.Mobile", "Healthy.Mobile.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("Healthy.Mobile.slnx not found above the test assembly.");
    }

    private static IEnumerable<string> PageFiles() =>
        Directory.EnumerateFiles(Path.Combine(RepoRoot(), "Healthy.Mobile", "src"), "*.xaml", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                        && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal));

    /// <summary>Un style explicite dont le <c>TargetType</c> n'est pas celui du contrôle fait échouer le XAML interprété (InvalidCastException).</summary>
    [Fact]
    public void Given_XamlPages_When_ExplicitStyleIsApplied_Then_StyleTargetTypeMatchesTheControl()
    {
        var charter = XDocument.Load(Path.Combine(RepoRoot(), "Healthy.DesignSystem", "dist", "maui", "HealthyStyles.xaml"));
        var targets = charter.Descendants(Maui + "Style")
            .Where(s => s.Attribute(X + "Key") is not null)
            .ToDictionary(s => (string)s.Attribute(X + "Key")!, s => ((string?)s.Attribute("TargetType"))!);

        var mismatches = new List<string>();
        foreach (var file in PageFiles())
        {
            foreach (var element in XDocument.Load(file).Descendants().Where(e => e.Attribute("Style") is not null))
            {
                var match = StaticResourceStyle.Match((string)element.Attribute("Style")!);
                if (!match.Success)
                {
                    continue;
                }

                var key = match.Groups["key"].Value;
                if (!targets.TryGetValue(key, out var target))
                {
                    mismatches.Add($"{Path.GetFileName(file)}: style '{key}' is not defined in HealthyStyles.xaml");
                }
                else if (target != element.Name.LocalName)
                {
                    mismatches.Add($"{Path.GetFileName(file)}: style '{key}' targets {target} but is applied to {element.Name.LocalName}");
                }
            }
        }

        mismatches.ShouldBeEmpty();
    }

    /// <summary>
    /// Les applications dérivent de <c>HealthyApplication</c> (assembly UI) : à l'exécution, une source relative est cherchée dans l'assembly du type dérivé
    /// et n'est pas trouvée ; elle doit donc nommer l'assembly.
    /// </summary>
    [Fact]
    public void Given_HealthyApplication_When_MergingDictionaries_Then_EverySourceNamesTheUiAssembly()
    {
        var file = Path.Combine(RepoRoot(), "Healthy.Mobile", "src", "Healthy.Mobile.UI", "HealthyApplication.xaml");
        var sources = XDocument.Load(file).Descendants(Maui + "ResourceDictionary").Select(d => (string?)d.Attribute("Source")).Where(s => s is not null).ToList();

        sources.ShouldNotBeEmpty();
        sources.ShouldAllBe(s => s!.EndsWith(";assembly=Healthy.Mobile.UI", StringComparison.Ordinal));
    }
}
