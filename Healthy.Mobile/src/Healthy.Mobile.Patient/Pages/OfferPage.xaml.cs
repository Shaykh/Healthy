using System.Globalization;
using Healthy.Mobile.Core.Appointments;
using Healthy.Mobile.Core.ViewModels;
using Healthy.Mobile.UI.Localization;

namespace Healthy.Mobile.Patient.Pages;

/// <summary>Créneau libéré proposé à un inscrit (US-037), ouvert depuis une notification.</summary>
[QueryProperty(nameof(OfferRef), "offerId")]
public partial class OfferPage : ContentPage
{
    private readonly WaitlistOfferViewModel _viewModel;

    public OfferPage(WaitlistOfferViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = viewModel;
        viewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName != nameof(WaitlistOfferViewModel.Offer) || viewModel.Offer is not { } offer)
            {
                return;
            }

            var culture = CultureInfo.CurrentUICulture;
            WhenLabel.Text = AbidjanTime.ToLocal(offer.Slot.Start).ToString("f", culture);
            ExpiryLabel.Text = string.Format(culture, UiLocalizer.Current.Get("offer.expires"), AbidjanTime.ToLocal(offer.ExpiresAt).ToString("g", culture));
        };
    }

    /// <summary>Offre (paramètre de navigation <c>offerId</c>).</summary>
    public string? OfferRef { get; set; }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (Guid.TryParse(OfferRef, out var id))
        {
            await _viewModel.LoadAsync(id);
        }
    }

    private async void OnSignInClicked(object? sender, EventArgs e) => await Shell.Current.GoToAsync("//account");

    private async void OnBookClicked(object? sender, EventArgs e)
    {
        if (_viewModel.ToBookingRequest() is { } request)
        {
            await Shell.Current.GoToAsync("booking", new Dictionary<string, object> { ["request"] = request });
        }
    }
}
