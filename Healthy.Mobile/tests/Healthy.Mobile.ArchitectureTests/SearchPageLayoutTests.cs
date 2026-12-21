using System.Xml.Linq;
using Shouldly;

namespace Healthy.Mobile.ArchitectureTests;

/// <summary>
/// Mise en page de la recherche (ANO-14-08) : en vue liste, le panneau de recherche est l'en-tête de la liste des résultats et défile avec elle,
/// sans hauteur plafonnée ; en vue carte, il est déplacé au-dessus de la carte (code-behind), dans un hôte défilant.
/// Les projets MAUI ne sont pas chargeables par un projet <c>net10.0</c> : la règle lit la source XAML.
/// </summary>
public class SearchPageLayoutTests
{
    private static readonly XNamespace Maui = "http://schemas.microsoft.com/dotnet/2021/maui";
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2009/xaml";

    private static string SearchPagePath()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Healthy.Mobile", "Healthy.Mobile.slnx")))
        {
            directory = directory.Parent;
        }

        var root = directory?.FullName ?? throw new InvalidOperationException("Healthy.Mobile.slnx not found above the test assembly.");
        return Path.Combine(root, "Healthy.Mobile", "src", "Healthy.Mobile.Patient", "Pages", "SearchPage.xaml");
    }

    private static XDocument SearchPage() => XDocument.Load(SearchPagePath());

    [Fact]
    public void Given_SearchPage_When_Read_Then_TheSearchPanelIsTheHeaderOfTheResultsList()
    {
        var page = SearchPage();

        var list = page.Descendants(Maui + "CollectionView").Single(e => (string?)e.Attribute("AutomationId") == "ResultsList");
        var header = list.Element(Maui + "CollectionView.Header").ShouldNotBeNull("the search panel must scroll with the results");
        header.Elements().Single().Attribute(X + "Name")?.Value.ShouldBe("SearchPanel");
    }

    /// <summary>
    /// ANO-14-12 : déplacer le panneau entre deux parents (en-tête de la liste, puis hôte au-dessus de la carte) arrête l'application sur Android
    /// (« The specified child already has a parent ») : la vue native reste attachée à l'ancien parent. Le panneau ne quitte jamais l'en-tête.
    /// </summary>
    [Fact]
    public void Given_SearchPage_When_SwitchingBetweenListAndMap_Then_TheSearchPanelNeverChangesParent()
    {
        var page = SearchPage();
        var codeBehind = File.ReadAllText(SearchPagePath() + ".cs");

        codeBehind.ShouldNotContain(".Header =");
        codeBehind.ShouldNotContain(".Content =");
        page.Descendants(Maui + "CollectionView").Single(e => (string?)e.Attribute("AutomationId") == "ResultsList")
            .Attribute("IsVisible").ShouldBeNull("the list hosts the search panel: it stays visible in both views");
    }

    [Fact]
    public void Given_SearchPage_When_Read_Then_NothingCapsTheHeightOfTheSearchPanelInTheListView()
    {
        var panel = SearchPage().Descendants().Single(e => (string?)e.Attribute(X + "Name") == "SearchPanel");

        panel.AncestorsAndSelf().ShouldAllBe(e => e.Attribute("MaximumHeightRequest") == null && e.Attribute("HeightRequest") == null);
    }
}
