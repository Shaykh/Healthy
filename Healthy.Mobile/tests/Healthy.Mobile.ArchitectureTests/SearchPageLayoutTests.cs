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

    private static XDocument SearchPage()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Healthy.Mobile", "Healthy.Mobile.slnx")))
        {
            directory = directory.Parent;
        }

        var root = directory?.FullName ?? throw new InvalidOperationException("Healthy.Mobile.slnx not found above the test assembly.");
        return XDocument.Load(Path.Combine(root, "Healthy.Mobile", "src", "Healthy.Mobile.Patient", "Pages", "SearchPage.xaml"));
    }

    [Fact]
    public void Given_SearchPage_When_Read_Then_TheSearchPanelIsTheHeaderOfTheResultsList()
    {
        var page = SearchPage();

        var list = page.Descendants(Maui + "CollectionView").Single(e => (string?)e.Attribute("AutomationId") == "ResultsList");
        var header = list.Element(Maui + "CollectionView.Header").ShouldNotBeNull("the search panel must scroll with the results");
        header.Elements().Single().Attribute(X + "Name")?.Value.ShouldBe("SearchPanel");
    }

    [Fact]
    public void Given_SearchPage_When_Read_Then_NothingCapsTheHeightOfTheSearchPanelInTheListView()
    {
        var panel = SearchPage().Descendants().Single(e => (string?)e.Attribute(X + "Name") == "SearchPanel");

        panel.AncestorsAndSelf().ShouldAllBe(e => e.Attribute("MaximumHeightRequest") == null && e.Attribute("HeightRequest") == null);
    }
}
