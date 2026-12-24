using Healthy.Mobile.Core.ViewModels;

namespace Healthy.Mobile.Patient.Pages;

/// <summary>Inscription sur la liste d'attente d'un praticien (US-037).</summary>
[QueryProperty(nameof(ProfessionalRef), "professionalId")]
[QueryProperty(nameof(ProfessionalLabel), "professionalName")]
public partial class WaitlistJoinPage : ContentPage
{
    private readonly WaitlistJoinViewModel _viewModel;

    public WaitlistJoinPage(WaitlistJoinViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = viewModel;
        viewModel.Persons.CollectionChanged += (_, _) => PersonButtons.Build(PersonChoices, viewModel.Persons, viewModel.SelectPerson);
        viewModel.PropertyChanged += (_, _) => PersonButtons.Mark(PersonChoices, viewModel.SelectedPerson);
    }

    /// <summary>Praticien (paramètre de navigation <c>professionalId</c>).</summary>
    public string? ProfessionalRef { get; set; }

    /// <summary>Nom affiché du praticien.</summary>
    public string? ProfessionalLabel { get; set; }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (Guid.TryParse(ProfessionalRef, out var id))
        {
            await _viewModel.LoadAsync(id, Uri.UnescapeDataString(ProfessionalLabel ?? string.Empty));
        }
    }

    private async void OnSignInClicked(object? sender, EventArgs e) => await Shell.Current.GoToAsync("//account");

    private async void OnJoinClicked(object? sender, EventArgs e) => await _viewModel.JoinAsync();
}
