using Healthy.Mobile.Core.Appointments;
using Healthy.Mobile.Core.Directory;
using Healthy.Mobile.Core.ViewModels;
using Healthy.Mobile.UI.Controls;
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
        slots.Days.CollectionChanged += (_, _) =>
        {
            Picker.Days = slots.Days.ToList();
            SlotsCard.IsVisible = slots.Days.Count > 0;
        };
        slots.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(SlotPickerViewModel.SelectedAct) or nameof(SlotPickerViewModel.SelectedSlot) or nameof(SlotPickerViewModel.WindowEnd))
            {
                RefreshSlots();
            }
        };
        SiteMap.CreateWhenReached(Scroller);
        SiteMap.Configure(options);
        viewModel.PropertyChanged += (_, _) => Refresh();
    }

    /// <summary>Identifiant de la fiche (paramètre de navigation <c>id</c>), reçu de la recherche, des favoris ou du lien partagé. Ne pas nommer <c>Id</c> : masquerait <c>Element.Id</c> (ANO-14-10).</summary>
    public string? ProfileId { get; set; }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (Guid.TryParse(ProfileId, out var id) && _viewModel.Profile?.Id == id)
        {
            // Retour sur la fiche déjà affichée : seuls les créneaux et le favori peuvent avoir changé.
            await Task.WhenAll(_slots.RefreshAsync(), _viewModel.RefreshAsync());
        }
        else if (id != Guid.Empty)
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
            var button = new SelectionButton { Text = act.Label, BindingContext = act, AutomationId = $"ActChoice-{act.Label}" };
            button.Clicked += async (_, _) => await _slots.SelectActAsync(act);
            ActChoices.Children.Add(button);
        }
    }

    private void RefreshSlots()
    {
        // Dates de la fenêtre toujours affichées, dès l'ouverture de la fiche (ANO-15-010).
        var culture = System.Globalization.CultureInfo.CurrentUICulture;
        WindowLabel.Text = string.Format(
            culture,
            UiLocalizer.Current.Get(_slots.WindowDays == SlotPickerViewModel.ReducedDays ? "slots.window_range_reduced" : "slots.window_range"),
            _slots.WindowStart.ToString("d MMMM", culture),
            _slots.WindowEnd.ToString("d MMMM", culture));
        ChooseActLabel.IsVisible = _slots.HasActs && _slots.SelectedAct is null;
        Picker.SelectedSlot = _slots.SelectedSlot;
        foreach (var button in ActChoices.Children.OfType<SelectionButton>())
        {
            button.IsChosen = ReferenceEquals(button.BindingContext, _slots.SelectedAct);
        }
    }

    private async void OnSlotSelected(object? sender, SlotModel slot)
    {
        _slots.SelectSlot(slot);
        if (_viewModel.Profile is { } profile)
        {
            var request = new BookingRequest(new SlotSelectionModel(profile.Id, slot.SiteId, slot.ActId, slot.Start, slot.Id));
            await Shell.Current.GoToAsync("booking", new Dictionary<string, object> { ["request"] = request });
        }
    }

    private async void OnJoinWaitlistClicked(object? sender, EventArgs e)
    {
        if (_viewModel.Profile is { } profile)
        {
            await Shell.Current.GoToAsync($"waitlist-join?professionalId={profile.Id}&professionalName={Uri.EscapeDataString(profile.DisplayName)}");
        }
    }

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
