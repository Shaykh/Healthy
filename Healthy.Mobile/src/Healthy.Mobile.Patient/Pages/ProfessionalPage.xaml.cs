using Healthy.Mobile.Core.Appointments;
using Healthy.Mobile.Core.Directory;
using Healthy.Mobile.Core.ViewModels;
using Healthy.Mobile.UI.Localization;

namespace Healthy.Mobile.Patient.Pages;

/// <summary>Fiche publique d'un praticien (US-023, US-025 à US-027) : actes, tarifs, acompte, lieux, itinéraire, partage, favori après connexion.</summary>
[QueryProperty(nameof(ProfileId), "id")]
public partial class ProfessionalPage : ContentPage
{
    private readonly ProfessionalViewModel _viewModel;
    private readonly SlotPickerViewModel _slots;

    public ProfessionalPage(ProfessionalViewModel viewModel, SlotPickerViewModel slots, DirectoryOptions options)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _slots = slots;
        BindingContext = viewModel;
        SlotsSection.BindingContext = slots;
        slots.Days.CollectionChanged += (_, _) => Picker.Days = slots.Days.ToList();
        slots.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(SlotPickerViewModel.SelectedAct) or nameof(SlotPickerViewModel.SelectedSlot) or nameof(SlotPickerViewModel.WindowDays) or nameof(SlotPickerViewModel.WindowStart))
            {
                RefreshSlots();
            }
        };
        SiteMap.Configure(options);
        viewModel.PropertyChanged += (_, _) => Refresh();
    }

    /// <summary>Identifiant de la fiche (paramètre de navigation <c>id</c>), reçu de la recherche, des favoris ou du lien partagé. Ne pas nommer <c>Id</c> : masquerait <c>Element.Id</c> (ANO-14-10).</summary>
    public string? ProfileId { get; set; }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (Guid.TryParse(ProfileId, out var id))
        {
            await _viewModel.LoadAsync(id);
            if (_viewModel.Profile is { } profile)
            {
                BuildActChoices(profile.Acts.Where(a => a.OnlineBooking).ToList());
                await _slots.InitializeAsync(profile.Id, profile.Acts);
            }
        }

        Refresh();
        RefreshSlots();
    }

    /// <summary>Un bouton par acte ; l'acte choisi est celui du style principal, les autres du style secondaire.</summary>
    private void BuildActChoices(IReadOnlyList<ActModel> acts)
    {
        ActChoices.Children.Clear();
        foreach (var act in acts)
        {
            var button = new Button { Text = act.Label, Margin = new Thickness(0, 0, 8, 8), BindingContext = act, AutomationId = $"ActChoice-{act.Label}" };
            button.Clicked += async (_, _) => await _slots.SelectActAsync(act);
            ActChoices.Children.Add(button);
        }
    }

    private void RefreshSlots()
    {
        WindowLabel.Text = _slots.CanGoBack
            ? string.Format(
                System.Globalization.CultureInfo.CurrentUICulture,
                UiLocalizer.Current.Get("slots.window_range"),
                _slots.WindowStart.ToString("d MMMM", System.Globalization.CultureInfo.CurrentUICulture),
                _slots.WindowStart.AddDays(_slots.WindowDays - 1).ToString("d MMMM", System.Globalization.CultureInfo.CurrentUICulture))
            : UiLocalizer.Current.Get(_slots.WindowDays == SlotPickerViewModel.ReducedDays ? "slots.window_reduced" : "slots.window_normal");
        ChooseActLabel.IsVisible = _slots.HasActs && _slots.SelectedAct is null;
        Picker.SelectedSlot = _slots.SelectedSlot;
        foreach (var button in ActChoices.Children.OfType<Button>())
        {
            var chosen = ReferenceEquals(button.BindingContext, _slots.SelectedAct);
            button.Style = (Style?)Application.Current?.Resources[chosen ? "HyButton" : "HySecondaryButton"];
        }
    }

    private void OnSlotSelected(object? sender, SlotModel slot) => _slots.SelectSlot(slot);

    private async void OnRetrySlotsClicked(object? sender, EventArgs e) => await _slots.LoadAsync();

    private async void OnPreviousWindowClicked(object? sender, EventArgs e) => await _slots.MoveWindowAsync(-1);

    private async void OnNextWindowClicked(object? sender, EventArgs e) => await _slots.MoveWindowAsync(1);

    private void Refresh()
    {
        FavoriteButton.Text = UiLocalizer.Current.Get(_viewModel.IsFavorite ? "profile.favorite_remove" : "profile.favorite_add");
        SiteMap.Markers = _viewModel.MapPosition is { } position ? [new MapMarker(null, null, _viewModel.Profile?.DisplayName ?? string.Empty, position)] : [];
        SiteMap.IsActive = _viewModel.MapAllowed;
    }

    private async void OnFavoriteClicked(object? sender, EventArgs e) => await _viewModel.ToggleFavoriteAsync();

    private async void OnShareClicked(object? sender, EventArgs e) => await _viewModel.ShareAsync();

    private async void OnSignInClicked(object? sender, EventArgs e) => await Shell.Current.GoToAsync("//account");

    private async void OnRouteClicked(object? sender, EventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is SiteModel site)
        {
            await _viewModel.OpenRouteAsync(site);
        }
    }
}
