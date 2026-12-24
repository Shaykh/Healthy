using Healthy.Mobile.Core.Agenda;
using Healthy.Mobile.Core.ViewModels;
using Healthy.Mobile.UI.Localization;
using Microsoft.Maui.Controls.Shapes;

namespace Healthy.Mobile.UI.Controls;

/// <summary>
/// Un rendez-vous (composant AppointmentCard de la charte) : jour, horaire d'Abidjan, praticien, lieu, personne, acte s'il est connu, et statut dit par
/// une couleur de rôle, une icône et un mot (jamais la couleur seule). La carte est lue d'un bloc par le lecteur d'écran.
/// </summary>
public sealed class AppointmentCardView : ContentView
{
    /// <summary>Rendez-vous à afficher.</summary>
    public static readonly BindableProperty CardProperty = BindableProperty.Create(
        nameof(Card), typeof(AppointmentCardModel), typeof(AppointmentCardView), null, propertyChanged: (view, _, _) => ((AppointmentCardView)view).Rebuild());

    /// <summary>Rendez-vous à afficher.</summary>
    public AppointmentCardModel? Card
    {
        get => (AppointmentCardModel?)GetValue(CardProperty);
        set => SetValue(CardProperty, value);
    }

    private void Rebuild()
    {
        if (Card is not { } card)
        {
            Content = null;
            return;
        }

        var appointment = card.Appointment;
        var style = card.Style;
        var status = UiLocalizer.Current.Get(style.LabelKey);
        var icon = new Label { Text = style.Glyph, FontFamily = "MaterialSymbolsRounded", FontSize = 24, VerticalOptions = LayoutOptions.Center };
        ThemeColors.Bind(icon, Label.TextColorProperty, "HyTextPrimary");
        var lines = new VerticalStackLayout { Spacing = ThemeColors.Space("HySpace8", 8) };
        var spoken = new List<string>();

        void Add(string? text, string styleKey)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return;
            }

            var label = new Label { Text = text };
            if (ThemeColors.StyleOf(styleKey) is { } textStyle)
            {
                label.Style = textStyle;
            }

            lines.Children.Add(label);
            spoken.Add(text);
        }

        Add(card.DateLabel, "HyH4");
        Add(card.TimeRange, "HyDataStrong");
        lines.Children.Add(new HorizontalStackLayout
        {
            Spacing = ThemeColors.Space("HySpace8", 8),
            Children = { icon, new Label { Text = status, VerticalOptions = LayoutOptions.Center, Style = ThemeColors.StyleOf("HyBody") } },
        });
        spoken.Add(status);
        Add(appointment.ProfessionalName, "HyBody");
        Add(appointment.SiteName, "HyBodySm");
        Add(card.PersonName, "HyBodySm");
        Add(appointment.ActLabel, "HyBodySm");
        Add(appointment.Code, "HyCaption");

        var border = new Border
        {
            Padding = new Thickness(12),
            StrokeShape = new RoundRectangle { CornerRadius = 8 },
            StrokeThickness = 2,
            Content = lines,
        };
        ThemeColors.Bind(border, VisualElement.BackgroundColorProperty, style.Role == AgendaRole.Danger ? "HyDangerContainer" : "HySurfaceSubtle");
        ThemeColors.BindBrush(border, Border.StrokeProperty, style.Role == AgendaRole.Danger ? "HyDangerBorder" : "HyBorderDefault");
        SemanticProperties.SetDescription(border, string.Join(", ", spoken));
        Content = border;
    }
}
