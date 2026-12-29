using System.Xml.Linq;
using Shouldly;

namespace Healthy.Mobile.ArchitectureTests;

/// <summary>
/// Barre de titre des deux applications (ANO-17-010) : sans <c>Shell.ForegroundColor</c>, MAUI dessine la flèche de retour en blanc, invisible sur la
/// surface claire de la charte. La couleur est celle du titre, dans les deux thèmes. Les projets MAUI ne sont pas chargeables par un projet
/// <c>net10.0</c> : la règle lit la source XAML.
/// </summary>
public class ShellAppearanceTests
{
    [Theory]
    [InlineData("Healthy.Mobile.Patient")]
    [InlineData("Healthy.Mobile.Pro")]
    public void Given_AppShell_When_Read_Then_TheBackArrowHasTheColorOfTheTitle(string project)
    {
        var shell = AppShell(project);

        var titleColor = (string?)shell.Attribute("Shell.TitleColor");
        titleColor.ShouldNotBeNullOrWhiteSpace();
        ((string?)shell.Attribute("Shell.ForegroundColor")).ShouldBe(titleColor);
    }

    private static XElement AppShell(string project)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Healthy.Mobile", "Healthy.Mobile.slnx")))
        {
            directory = directory.Parent;
        }

        var root = directory?.FullName ?? throw new InvalidOperationException("Healthy.Mobile.slnx not found above the test assembly.");
        return XDocument.Load(Path.Combine(root, "Healthy.Mobile", "src", project, "AppShell.xaml")).Root!;
    }
}
