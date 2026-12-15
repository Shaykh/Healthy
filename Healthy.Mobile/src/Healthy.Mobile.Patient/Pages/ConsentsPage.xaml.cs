using Healthy.Mobile.Core.Patients;
using Healthy.Mobile.Core.ViewModels;

namespace Healthy.Mobile.Patient.Pages;

/// <summary>Consentements d'une personne (soi ou un proche) : liste, retrait et rétablissement ; lecture seule pour un aidant (US-005).</summary>
[QueryProperty(nameof(PatientId), "patientId")]
[QueryProperty(nameof(ReadOnly), "readOnly")]
public partial class ConsentsPage : ContentPage
{
    private readonly ConsentsViewModel _viewModel;
    private readonly RegistrationGate _gate;

    public ConsentsPage(ConsentsViewModel viewModel, RegistrationGate gate)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _gate = gate;
        BindingContext = viewModel;
    }

    /// <summary>Identifiant du proche (absent : soi), reçu de l'écran Proches.</summary>
    public string? PatientId { get; set; }

    /// <summary>Vrai (texte « true ») pour un aidant : lecture seule.</summary>
    public string? ReadOnly { get; set; }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (PatientId is null && await RegistrationRedirect.GoIfIncompleteAsync(_gate))
        {
            return;
        }

        Guid? patient = Guid.TryParse(PatientId, out var id) ? id : null;
        await _viewModel.LoadAsync(patient, string.Equals(ReadOnly, "true", StringComparison.OrdinalIgnoreCase));
    }

    private void OnReadTextClicked(object? sender, EventArgs e)
    {
        if (sender is BindableObject { BindingContext: ConsentItem item })
        {
            _viewModel.ReadTextCommand.Execute(item);
        }
    }

    private async void OnToggleClicked(object? sender, EventArgs e)
    {
        if (sender is BindableObject { BindingContext: ConsentItem item })
        {
            await _viewModel.ToggleCommand.ExecuteAsync(item);
        }
    }
}
