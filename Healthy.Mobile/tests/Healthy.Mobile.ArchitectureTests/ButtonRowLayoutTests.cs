using System.Xml.Linq;
using Shouldly;

namespace Healthy.Mobile.ArchitectureTests;

/// <summary>
/// Rangées de boutons (ANO-14-09) : un <c>HorizontalStackLayout</c> ne passe jamais à la ligne ; sur un téléphone étroit ou en gros caractères,
/// le dernier bouton sort de l'écran ; dans une <c>Grid</c> à colonnes, le texte d'un bouton est tronqué. Une rangée de plusieurs boutons est donc un
/// <c>FlexLayout</c> qui passe à la ligne (<c>Wrap="Wrap"</c>).
/// </summary>
public class ButtonRowLayoutTests
{
    private static readonly XNamespace Maui = "http://schemas.microsoft.com/dotnet/2021/maui";

    private static IEnumerable<string> XamlFiles()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Healthy.Mobile", "Healthy.Mobile.slnx")))
        {
            directory = directory.Parent;
        }

        var root = directory?.FullName ?? throw new InvalidOperationException("Healthy.Mobile.slnx not found above the test assembly.");
        return Directory.EnumerateFiles(Path.Combine(root, "Healthy.Mobile", "src"), "*.xaml", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                        && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal));
    }

    [Fact]
    public void Given_MobilePages_When_SeveralButtonsShareARow_Then_TheRowWrapsInsteadOfOverflowing()
    {
        var offenders = new List<string>();
        foreach (var file in XamlFiles())
        {
            var document = XDocument.Load(file);
            offenders.AddRange(document.Descendants(Maui + "HorizontalStackLayout")
                .Where(row => row.Elements(Maui + "Button").Count() >= 2)
                .Select(row => $"{Path.GetFileName(file)}: {string.Join(", ", row.Elements(Maui + "Button").Select(b => (string?)b.Attribute("AutomationId")))}"));
            offenders.AddRange(document.Descendants(Maui + "FlexLayout")
                .Where(row => row.Elements(Maui + "Button").Count() >= 2 && (string?)row.Attribute("Wrap") != "Wrap")
                .Select(row => $"{Path.GetFileName(file)}: FlexLayout without Wrap=\"Wrap\""));
            // Grille à colonnes (ANO-15-011) : chaque bouton est limité à sa colonne et Android tronque son texte (« Jours précédents » devient « Jours »).
            offenders.AddRange(document.Descendants(Maui + "Grid")
                .Where(row => row.Attribute("ColumnDefinitions") is not null && row.Elements(Maui + "Button").Count() >= 2)
                .Select(row => $"{Path.GetFileName(file)}: Grid columns: {string.Join(", ", row.Elements(Maui + "Button").Select(b => (string?)b.Attribute("AutomationId")))}"));
        }

        offenders.ShouldBeEmpty();
    }
}
