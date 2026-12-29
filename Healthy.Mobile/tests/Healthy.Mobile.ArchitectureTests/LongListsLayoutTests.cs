using System.Xml.Linq;
using Shouldly;

namespace Healthy.Mobile.ArchitectureTests;

/// <summary>
/// Listes longues de l'application Patient, notifications et rendez-vous (ANO-17-011) : <c>CollectionView</c>, qui ne dessine que les lignes visibles, hors de tout <c>ScrollView</c> (il lui donnerait une
/// hauteur sans borne et toutes les lignes seraient dessinées). Les projets MAUI ne sont pas chargeables par un projet <c>net10.0</c> : la règle lit la source XAML.
/// </summary>
public class LongListsLayoutTests
{
    private static readonly XNamespace Maui = "http://schemas.microsoft.com/dotnet/2021/maui";

    private static string Patient(params string[] parts)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Healthy.Mobile", "Healthy.Mobile.slnx")))
        {
            directory = directory.Parent;
        }

        var root = directory?.FullName ?? throw new InvalidOperationException("Healthy.Mobile.slnx not found above the test assembly.");
        return Path.Combine([root, "Healthy.Mobile", "src", "Healthy.Mobile.Patient", .. parts]);
    }

    [Theory]
    [InlineData("NotificationsPage", "{Binding Items}")]
    [InlineData("MyAppointmentsPage", "{Binding Groups}")]
    public void Given_ALongList_When_Read_Then_OnlyTheVisibleRowsAreDrawn(string name, string source)
    {
        var page = XDocument.Load(Patient("Pages", $"{name}.xaml"));

        var list = page.Descendants(Maui + "CollectionView").ShouldHaveSingleItem();
        ((string?)list.Attribute("ItemsSource")).ShouldBe(source);
        list.Ancestors(Maui + "ScrollView").ShouldBeEmpty();
        list.Ancestors(Maui + "VerticalStackLayout").ShouldBeEmpty();
    }

    /// <summary>La carte coûte cher à créer : elle attend que la personne y arrive, et un marqueur inchangé ne la recrée pas (ANO-17-011).</summary>
    [Theory]
    [InlineData("ProfessionalPage")]
    [InlineData("EstablishmentPage")]
    public void Given_AProfilePage_When_Read_Then_TheMapIsCreatedOnlyWhenReached(string name)
    {
        XDocument.Load(Patient("Pages", $"{name}.xaml")).Descendants(Maui + "ScrollView").Single()
            .Attributes().ShouldContain(a => a.Name.LocalName == "Name" && a.Value == "Scroller");
        File.ReadAllText(Patient("Pages", $"{name}.xaml.cs")).ShouldContain("SiteMap.CreateWhenReached(Scroller)");
        File.ReadAllText(Patient("Controls", "DirectoryMapView.cs")).ShouldContain("SequenceEqual");
    }
}
