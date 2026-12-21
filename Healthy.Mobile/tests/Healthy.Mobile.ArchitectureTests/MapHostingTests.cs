using System.Xml.Linq;
using Shouldly;

namespace Healthy.Mobile.ArchitectureTests;

/// <summary>
/// Cartes Mapsui (D12, ANO-14-11) : le contrôle de carte dessine dans une surface SkiaSharp (<c>SKGLView</c>), dont le gestionnaire MAUI n'est enregistré
/// que par <c>UseSkiaSharp()</c> au démarrage. Sans lui, l'application s'arrête à l'affichage de la première carte (<c>HandlerNotFoundException</c>).
/// Les projets MAUI ne sont pas chargeables par un projet <c>net10.0</c> : la règle lit les sources.
/// </summary>
public class MapHostingTests
{
    private static string MobileSrc()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Healthy.Mobile", "Healthy.Mobile.slnx")))
        {
            directory = directory.Parent;
        }

        return Path.Combine(directory?.FullName ?? throw new InvalidOperationException("Healthy.Mobile.slnx not found above the test assembly."), "Healthy.Mobile", "src");
    }

    [Fact]
    public void Given_AnAppThatReferencesMapsui_When_Starting_Then_ItRegistersTheSkiaSharpHandlers()
    {
        var apps = Directory.EnumerateFiles(MobileSrc(), "*.csproj", SearchOption.AllDirectories)
            .Where(p => XDocument.Load(p).Descendants("PackageReference").Any(r => (string?)r.Attribute("Include") == "Mapsui.Maui"))
            .ToList();

        apps.ShouldNotBeEmpty();
        foreach (var project in apps)
        {
            // Lignes mises en commentaire ignorées (REV-14-012) : un appel commenté n'enregistre rien.
            var program = string.Join("\n", File.ReadAllLines(Path.Combine(Path.GetDirectoryName(project)!, "MauiProgram.cs"))
                .Select(line => line.TrimStart()).Where(line => !line.StartsWith("//", StringComparison.Ordinal)));
            program.ShouldContain(".UseSkiaSharp()", customMessage: $"{Path.GetFileName(project)} uses Mapsui but does not call UseSkiaSharp()");
        }
    }
}
