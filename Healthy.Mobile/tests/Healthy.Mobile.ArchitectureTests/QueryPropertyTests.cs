using System.Text.RegularExpressions;
using Shouldly;

namespace Healthy.Mobile.ArchitectureTests;

/// <summary>
/// Paramètres de navigation Shell (ANO-14-10) : Shell affecte la propriété cible de <c>[QueryProperty]</c> par réflexion, sur son nom. Une propriété de la page
/// qui porte le nom d'un membre hérité de <c>Page</c> ou <c>Element</c> (par exemple <c>Id</c>, un <c>Guid</c> d'<c>Element</c>) le masque :
/// la recherche par réflexion devient ambiguë (<c>AmbiguousMatchException</c>) et l'application s'arrête à l'ouverture de la page.
/// Les projets MAUI ne sont pas chargeables par un projet <c>net10.0</c> : la règle lit les sources.
/// </summary>
public class QueryPropertyTests
{
    /// <summary>Nom de la propriété cible, par <c>nameof</c> ou en chaîne littérale (REV-14-012).</summary>
    private static readonly Regex QueryProperty = new(@"\[QueryProperty\((?:nameof\((?<name>\w+)\)|""(?<name>\w+)"")", RegexOptions.Compiled);

    /// <summary>Membres publics hérités de <c>ContentPage</c> qu'une page pourrait masquer par mégarde.</summary>
    private static readonly HashSet<string> InheritedMembers =
    [
        "Id", "Title", "Parent", "Handler", "Style", "StyleId", "ClassId", "AutomationId", "Padding", "Content", "BindingContext",
        "IsBusy", "IsEnabled", "IsVisible", "Window", "Navigation", "Resources", "Effects", "Behaviors", "Triggers", "IconImageSource",
    ];

    [Fact]
    public void Given_PagesWithNavigationParameters_When_Read_Then_NoTargetPropertyHidesAnInheritedMember()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Healthy.Mobile", "Healthy.Mobile.slnx")))
        {
            directory = directory.Parent;
        }

        var root = directory?.FullName ?? throw new InvalidOperationException("Healthy.Mobile.slnx not found above the test assembly.");
        var offenders = Directory.EnumerateFiles(Path.Combine(root, "Healthy.Mobile", "src"), "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .SelectMany(f => QueryProperty.Matches(File.ReadAllText(f)).Select(m => (File: Path.GetFileName(f), Name: m.Groups["name"].Value)))
            .Where(p => InheritedMembers.Contains(p.Name))
            .Select(p => $"{p.File}: {p.Name}")
            .ToList();

        offenders.ShouldBeEmpty();
    }
}
