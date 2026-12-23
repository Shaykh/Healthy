using Microsoft.Maui.Controls.Shapes;

namespace Healthy.Mobile.UI.Controls;

/// <summary>
/// Bouton de sélection à texte long (choix d'un acte) : un cadre et un libellé qui passe à la ligne <b>et grandit en hauteur</b> (ANO-15-011).
/// Un <c>Button</c> Android plus étroit que son texte passe à la ligne sans grandir et n'affiche que la première ligne
/// (« Consultation de pédiatrie longue » pour « Consultation de pédiatrie longue (45 min) »). Couleurs des boutons de la charte : choisi, celles du
/// bouton principal ; sinon, celles du bouton secondaire. L'état choisi est aussi annoncé aux lecteurs d'écran, pas seulement par la couleur.
/// </summary>
public sealed class SelectionButton : ContentView
{
    /// <summary>Texte du bouton.</summary>
    public static readonly BindableProperty TextProperty = BindableProperty.Create(
        nameof(Text), typeof(string), typeof(SelectionButton), string.Empty, propertyChanged: (view, _, _) => ((SelectionButton)view).Refresh());

    /// <summary>Le bouton porte la sélection courante.</summary>
    public static readonly BindableProperty IsChosenProperty = BindableProperty.Create(
        nameof(IsChosen), typeof(bool), typeof(SelectionButton), false, propertyChanged: (view, _, _) => ((SelectionButton)view).Refresh());

    private readonly Border _frame;
    private readonly Label _label;

    /// <summary>Crée le bouton.</summary>
    public SelectionButton()
    {
        _label = new Label
        {
            LineBreakMode = LineBreakMode.WordWrap,
            FontFamily = "LexendSemiBold",
            FontSize = 16,
            HorizontalTextAlignment = TextAlignment.Center,
            VerticalTextAlignment = TextAlignment.Center,
        };
        _frame = new Border
        {
            StrokeThickness = 2,
            StrokeShape = new RoundRectangle { CornerRadius = 10 },
            Padding = new Thickness(20, 10),
            MinimumHeightRequest = ThemeColors.Space("HyDensityTouchTargetComfortable", 44),
            Content = _label,
        };
        var tap = new TapGestureRecognizer();
        tap.Tapped += (_, _) => Clicked?.Invoke(this, EventArgs.Empty);
        _frame.GestureRecognizers.Add(tap);
        Content = _frame;
        Refresh();
    }

    /// <summary>Déclenché quand une personne touche le bouton.</summary>
    public event EventHandler? Clicked;

    /// <summary>Texte du bouton.</summary>
    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    /// <summary>Le bouton porte la sélection courante.</summary>
    public bool IsChosen
    {
        get => (bool)GetValue(IsChosenProperty);
        set => SetValue(IsChosenProperty, value);
    }

    private void Refresh()
    {
        _label.Text = Text;
        ThemeColors.BindBrush(_frame, Border.StrokeProperty, "HyPrimaryDefault");
        if (IsChosen)
        {
            ThemeColors.Bind(_frame, VisualElement.BackgroundColorProperty, "HyPrimaryDefault");
            ThemeColors.Bind(_label, Label.TextColorProperty, "HyTextOnPrimary");
        }
        else
        {
            _frame.BackgroundColor = Colors.Transparent;
            ThemeColors.Bind(_label, Label.TextColorProperty, "HyPrimaryDefault");
        }

        SemanticProperties.SetDescription(this, Text);
        SemanticProperties.SetHint(this, Core.Localization.LocalizerSources.Strings.GetString(IsChosen ? "slots.act_chosen" : "slots.act_choose") ?? string.Empty);
    }
}
