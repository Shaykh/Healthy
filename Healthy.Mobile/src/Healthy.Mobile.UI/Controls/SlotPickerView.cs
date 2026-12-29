using Healthy.Mobile.Core.Appointments;
using Healthy.Mobile.Core.ViewModels;

namespace Healthy.Mobile.UI.Controls;

/// <summary>
/// Sélecteur de créneaux (composant SlotPicker de la charte) : un titre par jour, les heures en boutons à la ligne, cible tactile d'au moins 44 points.
/// Heures d'Abidjan. Les couleurs viennent des rôles de la charte ; le créneau choisi se distingue aussi par son état sélectionné (accessibilité), pas
/// seulement par la couleur.
/// </summary>
public sealed class SlotPickerView : ContentView
{
    /// <summary>Jours à afficher.</summary>
    public static readonly BindableProperty DaysProperty = BindableProperty.Create(
        nameof(Days), typeof(IEnumerable<SlotDayModel>), typeof(SlotPickerView), null, propertyChanged: (view, _, _) => ((SlotPickerView)view).Rebuild());

    /// <summary>Créneau choisi.</summary>
    public static readonly BindableProperty SelectedSlotProperty = BindableProperty.Create(
        nameof(SelectedSlot), typeof(SlotModel), typeof(SlotPickerView), null, propertyChanged: (view, _, _) => ((SlotPickerView)view).MarkSelection());

    private readonly List<(Button Button, SlotModel Slot, bool Chosen)> _buttons = [];
    private int _generation;
    private readonly VerticalStackLayout _root = new() { Spacing = ThemeColors.Space("HySpace12", 12) };

    /// <summary>Crée le composant.</summary>
    public SlotPickerView()
    {
        Content = _root;
        SemanticProperties.SetDescription(this, Core.Localization.LocalizerSources.Strings.GetString("slots.title"));
    }

    /// <summary>Déclenché quand une personne touche un créneau (la réservation n'existe pas encore : l'appelant affiche un message).</summary>
    public event EventHandler<SlotModel>? SlotSelected;

    /// <summary>Jours à afficher.</summary>
    public IEnumerable<SlotDayModel>? Days
    {
        get => (IEnumerable<SlotDayModel>?)GetValue(DaysProperty);
        set => SetValue(DaysProperty, value);
    }

    /// <summary>Créneau choisi.</summary>
    public SlotModel? SelectedSlot
    {
        get => (SlotModel?)GetValue(SelectedSlotProperty);
        set => SetValue(SelectedSlotProperty, value);
    }

    /// <summary>Change le style des seuls boutons concernés : reconstruire tous les créneaux au toucher figeait l'écran (ANO-17-011).</summary>
    private void MarkSelection()
    {
        for (var index = 0; index < _buttons.Count; index++)
        {
            var (button, slot, chosen) = _buttons[index];
            var selected = SelectedSlot?.Id == slot.Id;
            if (selected != chosen)
            {
                button.Style = ButtonStyles.Selection(selected);
                _buttons[index] = (button, slot, selected);
            }
        }
    }

    private void Rebuild()
    {
        _root.Children.Clear();
        _buttons.Clear();
        AddDays((Days ?? []).ToList(), 0, ++_generation);
    }

    /// <summary>Dessine un jour, puis rend la main avant le suivant : tous les boutons d'une semaine d'un coup figeaient l'écran (ANO-17-011).</summary>
    private void AddDays(IReadOnlyList<SlotDayModel> days, int index, int generation)
    {
        if (generation != _generation || index >= days.Count)
        {
            return;
        }

        AddDay(days[index]);
        Dispatcher.Dispatch(() => AddDays(days, index + 1, generation));
    }

    private void AddDay(SlotDayModel day)
    {
        var title = new Label { Text = day.DayLabel };
        if (ThemeColors.StyleOf("HyH4") is { } headingStyle)
        {
            title.Style = headingStyle;
        }

        SemanticProperties.SetHeadingLevel(title, SemanticHeadingLevel.Level3);
        var slots = new FlexLayout { Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap, AlignItems = Microsoft.Maui.Layouts.FlexAlignItems.Center };
        foreach (var slot in day.Slots)
        {
            var chosen = SelectedSlot?.Id == slot.Id;
            var button = new Button { Text = slot.TimeLabel, Margin = new Thickness(0, 0, 8, 8), MinimumHeightRequest = 44, MinimumWidthRequest = 72, AutomationId = $"Slot-{slot.TimeLabel}" };
            button.Style = ButtonStyles.Selection(chosen);

            SemanticProperties.SetDescription(button, $"{day.DayLabel} {slot.TimeLabel}");
            button.Clicked += (_, _) =>
            {
                SelectedSlot = slot;
                SlotSelected?.Invoke(this, slot);
            };
            slots.Children.Add(button);
            _buttons.Add((button, slot, chosen));
        }

        _root.Children.Add(new VerticalStackLayout { Spacing = ThemeColors.Space("HySpace8", 8), Children = { title, slots } });
    }
}
