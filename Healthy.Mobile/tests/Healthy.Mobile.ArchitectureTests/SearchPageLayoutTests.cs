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

    /// <summary>ANO-14-13 : comme sur le web (ANO-14-06), le bouton de la vue affichée se distingue ; en vue carte, le panneau prend sa hauteur naturelle.</summary>
    [Fact]
    public void Given_SearchPage_When_SwitchingViews_Then_TheActiveViewButtonIsMarkedAndThePanelIsSizedWithoutScrolling()
    {
        var codeBehind = File.ReadAllText(SearchPagePath() + ".cs");

        codeBehind.ShouldContain("ListViewButton.Style =");
        codeBehind.ShouldContain("MapViewButton.Style =");
        codeBehind.ShouldContain("SearchMapLayout.PanelHeight(");
    }

    /// <summary>
    /// ANO-14-13 : en vue carte, le panneau est allégé pour tenir sans défilement au-dessus de la carte ; le titre (déjà dans la barre de navigation),
    /// l'interrupteur « données réduites » et l'accès à la couverture CMU ne sont affichés qu'en vue liste.
    /// </summary>
    [Theory]
    [InlineData("PanelTitle")]
    [InlineData("ReducedDataRow")]
    [InlineData("CoverageButton")]
    public void Given_SearchPage_When_ShowingTheMap_Then_SecondaryPanelElementsAreHidden(string name)
    {
        var element = SearchPage().Descendants().Single(e => (string?)e.Attribute(X + "Name") == name);

        element.Attribute("IsVisible")?.Value.ShouldBe("{Binding ShowMap, Converter={StaticResource Invert}}");
    }

    [Fact]
    public void Given_SearchPage_When_Read_Then_NothingCapsTheHeightOfTheSearchPanelInTheListView()
    {
        var panel = SearchPage().Descendants().Single(e => (string?)e.Attribute(X + "Name") == "SearchPanel");

        panel.AncestorsAndSelf().ShouldAllBe(e => e.Attribute("MaximumHeightRequest") == null && e.Attribute("HeightRequest") == null);
    }
}
