using Healthy.Mobile.UI.Localization;

namespace Healthy.Mobile.Patient.Controls;

/// <summary>Bandeau de message d'un écran : erreur et succès, par clé de ressource traduite dans la langue active.</summary>
public partial class StatusBanner : ContentView
{
    /// <summary>Clé de ressource du message d'erreur (vide : masqué).</summary>
    public static readonly BindableProperty ErrorKeyProperty = BindableProperty.Create(
        nameof(ErrorKey), typeof(string), typeof(StatusBanner), string.Empty, propertyChanged: (b, _, n) => ((StatusBanner)b).Show(((StatusBanner)b).ErrorBorder, ((StatusBanner)b).ErrorLabel, (string?)n));

    /// <summary>Clé de ressource du message de succès (vide : masqué).</summary>
    public static readonly BindableProperty SuccessKeyProperty = BindableProperty.Create(
        nameof(SuccessKey), typeof(string), typeof(StatusBanner), string.Empty, propertyChanged: (b, _, n) => ((StatusBanner)b).Show(((StatusBanner)b).SuccessBorder, ((StatusBanner)b).SuccessLabel, (string?)n));

    public StatusBanner()
    {
        InitializeComponent();
    }

    /// <summary>Clé du message d'erreur.</summary>
    public string ErrorKey
    {
        get => (string)GetValue(ErrorKeyProperty);
        set => SetValue(ErrorKeyProperty, value);
    }

    /// <summary>Clé du message de succès.</summary>
    public string SuccessKey
    {
        get => (string)GetValue(SuccessKeyProperty);
        set => SetValue(SuccessKeyProperty, value);
    }

    private void Show(Border border, Label label, string? key)
    {
        var visible = !string.IsNullOrEmpty(key);
        label.Text = visible ? UiLocalizer.Current.Get(key!) : string.Empty;
        border.IsVisible = visible;
        if (visible)
        {
            SemanticScreenReader.Announce(label.Text);
        }
    }
}
