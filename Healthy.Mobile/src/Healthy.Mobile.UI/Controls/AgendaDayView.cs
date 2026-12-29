using Healthy.Mobile.Core.Agenda;
using Healthy.Mobile.Core.Localization;
using Healthy.Mobile.UI.Localization;
using Microsoft.Maui.Controls.Shapes;

namespace Healthy.Mobile.UI.Controls;

/// <summary>
/// Un jour de l'agenda (composant AgendaDay de la charte, lecture seule) : plages, <b>blocages en pointillés</b> et rendez-vous dont le statut est dit
/// par une couleur de rôle, une icône et un mot (jamais la couleur seule). Heures d'Abidjan.
/// </summary>
public sealed class AgendaDayView : ContentView
{
    /// <summary>Jour à afficher.</summary>
    public static readonly BindableProperty DayProperty = BindableProperty.Create(
        nameof(Day), typeof(AgendaDayModel), typeof(AgendaDayView), null, propertyChanged: (view, _, _) => ((AgendaDayView)view).Rebuild());

    private readonly VerticalStackLayout _root = new() { Spacing = ThemeColors.Space("HySpace8", 8) };

    /// <summary>Crée le composant.</summary>
    public AgendaDayView()
    {
        Content = _root;
    }

    /// <summary>Jour à afficher.</summary>
    public AgendaDayModel? Day
    {
        get => (AgendaDayModel?)GetValue(DayProperty);
        set => SetValue(DayProperty, value);
    }

    private static string RoleKey(AgendaRole role) => role switch
    {
        AgendaRole.Primary => "HyPrimaryContainer",
        AgendaRole.Success => "HySuccessContainer",
        AgendaRole.Warning => "HyWarningContainer",
        AgendaRole.Info => "HyInfoContainer",
        AgendaRole.Danger => "HyDangerContainer",
        _ => "HySurfaceSubtle",
    };

    private static string BorderKey(AgendaRole role) => role switch
    {
        AgendaRole.Primary => "HyPrimaryDefault",
        AgendaRole.Success => "HySuccessBorder",
        AgendaRole.Warning => "HyWarningBorder",
        AgendaRole.Info => "HyInfoBorder",
        AgendaRole.Danger => "HyDangerBorder",
        _ => "HyBorderDefault",
    };

    private void Rebuild()
    {
        _root.Children.Clear();
        if (Day is not { } day)
        {
            return;
        }

        var title = new Label { Text = day.DayLabel };
        if (ThemeColors.StyleOf("HyH4") is { } headingStyle)
        {
            title.Style = headingStyle;
        }

        SemanticProperties.SetHeadingLevel(title, SemanticHeadingLevel.Level3);
        _root.Children.Add(title);
        if (day.Items.Count == 0)
        {
            var empty = new Label { Text = UiLocalizer.Current.Get("agenda.day_empty") };
            if (ThemeColors.StyleOf("HyBodySm") is { } bodyStyle)
            {
                empty.Style = bodyStyle;
            }

            _root.Children.Add(empty);
            return;
        }

        foreach (var item in day.Items)
        {
            _root.Children.Add(Row(item));
        }
    }

    /// <summary>Blocage : le mot et le motif ; rendez-vous : le mot, « Patient » et son code, l'acte (jamais de nom, D9).</summary>
    private static string Describe(AgendaItem item, string word) => item.Kind switch
    {
        AgendaItemKind.Block when item.Label is { Length: > 0 } reason => $"{word} : {reason}",
        AgendaItemKind.Appointment => string.Join(" · ", new[] { word, $"{UiLocalizer.Current.Get("agenda.patient")} {item.Code}".TrimEnd(), item.Label }.Where(p => !string.IsNullOrEmpty(p))),
        _ => word,
    };

    private static Border Row(AgendaItem item)
    {
        var style = AgendaItemStyles.For(item);
        var word = UiLocalizer.Current.Get(style.LabelKey);
        var icon = new Label { Text = style.Glyph, FontFamily = "MaterialSymbolsRounded", FontSize = 24, VerticalOptions = LayoutOptions.Center };
        ThemeColors.Bind(icon, Label.TextColorProperty, "HyTextPrimary");
        var time = new Label { Text = item.TimeRange };
        var label = new Label { Text = Describe(item, word), LineBreakMode = LineBreakMode.WordWrap };
        if (ThemeColors.StyleOf("HyDataStrong") is { } dataStyle)
        {
            time.Style = dataStyle;
        }

        if (ThemeColors.StyleOf("HyBody") is { } bodyStyle)
        {
            label.Style = bodyStyle;
        }

        // Grille et non rangée horizontale : la colonne du texte est bornée par l'écran, le libellé passe à la ligne (ANO-17-013).
        var content = new Grid
        {
            ColumnDefinitions = [new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star)],
            ColumnSpacing = ThemeColors.Space("HySpace12", 12),
        };
        content.Add(icon, 0);
        content.Add(new VerticalStackLayout { Children = { time, label } }, 1);
        var border = new Border
        {
            Padding = new Thickness(12),
            StrokeShape = new RoundRectangle { CornerRadius = 8 },
            StrokeThickness = 2,
            Content = content,
        };
        if (style.Dashed)
        {
            border.StrokeDashArray = [4, 3];
        }

        ThemeColors.Bind(border, VisualElement.BackgroundColorProperty, RoleKey(style.Role));
        ThemeColors.BindBrush(border, Border.StrokeProperty, BorderKey(style.Role));
        SemanticProperties.SetDescription(border, $"{item.TimeRange}, {label.Text}");
        return border;
    }
}
