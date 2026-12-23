using System.Xml.Linq;
using Shouldly;

namespace Healthy.Mobile.ArchitectureTests;

/// <summary>
/// Créneaux de la fiche praticien de l'application Patient (ANO-15-015) : les boutons de navigation entre périodes (chevrons, description lue
/// par le lecteur d'écran) se distinguent des créneaux, regroupés dans une carte. Les projets MAUI ne sont pas chargeables par un projet
/// <c>net10.0</c> : la règle lit la source XAML.
/// </summary>
public class ProfessionalPageSlotsLayoutTests
{
    private static readonly XNamespace Maui = "http://schemas.microsoft.com/dotnet/2021/maui";
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2009/xaml";

    private static XDocument ProfessionalPage()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Healthy.Mobile", "Healthy.Mobile.slnx")))
        {
            directory = directory.Parent;
        }

        var root = directory?.FullName ?? throw new InvalidOperationException("Healthy.Mobile.slnx not found above the test assembly.");
        return XDocument.Load(Path.Combine(root, "Healthy.Mobile", "src", "Healthy.Mobile.Patient", "Pages", "ProfessionalPage.xaml"));
    }

    [Fact]
    public void Given_ProfessionalPage_When_Read_Then_TheSlotsSitInACardApartFromTheNavigation()
    {
        var page = ProfessionalPage();

        var picker = page.Descendants().Single(e => (string?)e.Attribute(X + "Name") == "Picker");
        var card = picker.Parent.ShouldNotBeNull();
        card.Name.ShouldBe(Maui + "Border");
        ((string?)card.Attribute("Style")).ShouldBe("{StaticResource HyCard}");
        card.Descendants(Maui + "Button").ShouldBeEmpty("the period navigation stays outside the slots card");
    }

    [Fact]
    public void Given_ProfessionalPage_When_Read_Then_PeriodNavigationButtonsAreChevronsWithASpokenDescription()
    {
        var page = ProfessionalPage();

        foreach (var (id, chevron, key) in new[] { ("SlotsPrevious", "‹", "slots.previous"), ("SlotsNext", "›", "slots.next") })
        {
            var button = page.Descendants(Maui + "Button").Single(b => (string?)b.Attribute("AutomationId") == id);
            ((string?)button.Attribute("Text")).ShouldBe(chevron);
            ((string?)button.Attribute("SemanticProperties.Description")).ShouldBe($"{{loc:Translate {key}}}");
        }
    }
}
