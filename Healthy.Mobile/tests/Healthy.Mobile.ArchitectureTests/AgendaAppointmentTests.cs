using Shouldly;

namespace Healthy.Mobile.ArchitectureTests;

/// <summary>
/// Rendez-vous de l'agenda de Seneya Pro (D9) : le mot « Patient » et le code, jamais un nom ; l'acte s'il est connu. Le composant MAUI n'est pas
/// chargeable par un projet <c>net10.0</c> : la règle lit la source.
/// </summary>
public class AgendaAppointmentTests
{
    [Fact]
    public void Given_TheAgendaDayView_When_Read_Then_AnAppointmentShowsPatientAndCodeAloudToo()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Healthy.Mobile", "Healthy.Mobile.slnx")))
        {
            directory = directory.Parent;
        }

        var root = directory?.FullName ?? throw new InvalidOperationException("Healthy.Mobile.slnx not found above the test assembly.");
        var source = File.ReadAllText(Path.Combine(root, "Healthy.Mobile", "src", "Healthy.Mobile.UI", "Controls", "AgendaDayView.cs"));

        source.ShouldContain("\"agenda.patient\"");
        source.ShouldContain("item.Code");
        source.ShouldContain("SemanticProperties.SetDescription(border, $\"{item.TimeRange}, {label.Text}\")");
    }
}
