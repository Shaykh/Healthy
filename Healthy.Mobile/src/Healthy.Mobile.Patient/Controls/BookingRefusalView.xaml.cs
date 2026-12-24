using Healthy.Mobile.Core.ViewModels;
using Healthy.Mobile.UI.Localization;

namespace Healthy.Mobile.Patient.Controls;

/// <summary>
/// Explique un refus de réservation, de déplacement ou d'inscription que le patient peut lever : message, champs manquants et accès direct à ses
/// consentements, à son profil ou à la fiche du proche concerné. L'encadré est annoncé et reçoit le focus du lecteur d'écran.
/// </summary>
public partial class BookingRefusalView : ContentView
{
    /// <summary>Refus à expliquer (<see langword="null"/> : masqué).</summary>
    public static readonly BindableProperty RefusalProperty = BindableProperty.Create(
        nameof(Refusal), typeof(BookingRefusal), typeof(BookingRefusalView), null, propertyChanged: (b, _, _) => ((BookingRefusalView)b).Show());

    public BookingRefusalView()
    {
        InitializeComponent();
    }

    /// <summary>Refus à expliquer.</summary>
    public BookingRefusal? Refusal
    {
        get => (BookingRefusal?)GetValue(RefusalProperty);
        set => SetValue(RefusalProperty, value);
    }

    private void Show()
    {
        var refusal = Refusal;
        IsVisible = refusal is not null;
        if (refusal is null)
        {
            return;
        }

        var texts = UiLocalizer.Current;
        var details = new List<string>();
        if (refusal.IsConsent)
        {
            MessageLabel.Text = texts.Get("errors.appointment.consent_required");
            details.Add(texts.Get("refusal.consent_retry"));
            ActionButton.Text = texts.Get("refusal.consent_link");
        }
        else
        {
            var known = refusal.MissingFieldKeys.Count > 0;
            MessageLabel.Text = texts.Get(known ? "errors.appointment.profile_incomplete" : "refusal.unknown_profile");
            if (known)
            {
                details.Add($"{texts.Get("refusal.missing_title")} {string.Join(", ", refusal.MissingFieldKeys.Select(k => texts.Get(k)))}");
            }

            if (refusal.DependentId is null)
            {
                ActionButton.Text = texts.Get(known ? "refusal.profile_link" : "refusal.profile_view");
            }
            else
            {
                if (!refusal.CanEdit)
                {
                    details.Add(texts.Get("refusal.carer"));
                }

                ActionButton.Text = texts.Get(known && refusal.CanEdit ? "refusal.dependent_link" : "refusal.dependent_view");
            }
        }

        DetailLabel.Text = string.Join(Environment.NewLine, details);
        DetailLabel.IsVisible = details.Count > 0;
        SemanticScreenReader.Announce($"{MessageLabel.Text} {DetailLabel.Text}");
        Dispatcher.Dispatch(() => MessageLabel.SetSemanticFocus());
    }

    private async void OnActionClicked(object? sender, EventArgs e)
    {
        switch (Refusal)
        {
            case { IsConsent: true }:
                await Shell.Current.GoToAsync("consents");
                break;
            case { DependentId: { } dependentId }:
                // Paramètre d'objet à usage unique : aucun identifiant dans la route.
                await Shell.Current.GoToAsync("dependents", new ShellNavigationQueryParameters { { "dependentId", dependentId } });
                break;
            case not null:
                await Shell.Current.GoToAsync("profile");
                break;
        }
    }
}
