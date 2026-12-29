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
        var source = Source("AgendaDayView.cs");

        source.ShouldContain("\"agenda.patient\"");
        source.ShouldContain("item.Code");
        source.ShouldContain("SemanticProperties.SetDescription(border, $\"{item.TimeRange}, {label.Text}\")");
    }

    /// <summary>ANO-17-013 : une rangée <c>HorizontalStackLayout</c> ne borne pas la largeur, le texte y reste sur une ligne coupée par l'écran.</summary>
    [Fact]
    public void Given_TheAgendaDayView_When_Read_Then_TheTextOfARowCanWrap()
    {
        var source = Source("AgendaDayView.cs");

        source.ShouldNotContain("new HorizontalStackLayout");
        source.ShouldContain("LineBreakMode.WordWrap");
    }

    /// <summary>ANO-17-011 : toucher un créneau change le style des boutons, sans reconstruire tous les créneaux.</summary>
    [Fact]
    public void Given_TheSlotPicker_When_TheSelectionChanges_Then_TheSlotsAreNotRebuilt()
    {
        var source = Source("SlotPickerView.cs");

        var selection = source[source.IndexOf("SelectedSlotProperty = ", StringComparison.Ordinal)..];
        selection[..selection.IndexOf(';', StringComparison.Ordinal)].ShouldNotContain("Rebuild()");
    }

    private static string Source(string control)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Healthy.Mobile", "Healthy.Mobile.slnx")))
        {
            directory = directory.Parent;
        }

        var root = directory?.FullName ?? throw new InvalidOperationException("Healthy.Mobile.slnx not found above the test assembly.");
        return File.ReadAllText(Path.Combine(root, "Healthy.Mobile", "src", "Healthy.Mobile.UI", "Controls", control));
    }
}
