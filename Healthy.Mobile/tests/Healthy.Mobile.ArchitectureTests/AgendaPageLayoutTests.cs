using System.Xml.Linq;
using Shouldly;

namespace Healthy.Mobile.ArchitectureTests;

/// <summary>
/// Mise en page de l'agenda de Seneya Pro (ANO-15-015) : le choix du praticien est séparé du reste par une carte ; la bascule de vue (jour,
/// semaine) est faite de boutons de sélection, distincts des boutons de navigation dans le temps (chevrons et « Aujourd'hui »).
/// Les projets MAUI ne sont pas chargeables par un projet <c>net10.0</c> : la règle lit la source XAML.
/// </summary>
public class AgendaPageLayoutTests
{
    private static readonly XNamespace Maui = "http://schemas.microsoft.com/dotnet/2021/maui";
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2009/xaml";
    private static readonly XNamespace Ui = "clr-namespace:Healthy.Mobile.UI.Controls;assembly=Healthy.Mobile.UI";

    private static XDocument AgendaPage()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Healthy.Mobile", "Healthy.Mobile.slnx")))
        {
            directory = directory.Parent;
        }

        var root = directory?.FullName ?? throw new InvalidOperationException("Healthy.Mobile.slnx not found above the test assembly.");
        return XDocument.Load(Path.Combine(root, "Healthy.Mobile", "src", "Healthy.Mobile.Pro", "Pages", "AgendaPage.xaml"));
    }

    private static XElement Named(XDocument page, string name) =>
        page.Descendants().Single(e => (string?)e.Attribute(X + "Name") == name);

    [Fact]
    public void Given_AgendaPage_When_Read_Then_ThePractitionerChoiceSitsInItsOwnCard()
    {
        var panel = Named(AgendaPage(), "PractitionerPanel");

        panel.Name.ShouldBe(Maui + "Border");
        ((string?)panel.Attribute("Style")).ShouldBe("{StaticResource HyCard}");
    }

    [Fact]
    public void Given_AgendaPage_When_Read_Then_ViewChoicesAreSelectionButtonsAndNavigationButtonsAreOrdinaryButtons()
    {
        var page = AgendaPage();

        Named(page, "DayChoice").Name.ShouldBe(Ui + "SelectionButton");
        Named(page, "WeekChoice").Name.ShouldBe(Ui + "SelectionButton");
        var navigation = page.Descendants(Maui + "Button")
            .Where(b => ((string?)b.Attribute("AutomationId"))?.StartsWith("Agenda", StringComparison.Ordinal) == true)
            .Select(b => (string?)b.Attribute("AutomationId"))
            .ToList();
        navigation.ShouldBe(["AgendaPrevious", "AgendaToday", "AgendaNext"], ignoreOrder: true);
    }
}
