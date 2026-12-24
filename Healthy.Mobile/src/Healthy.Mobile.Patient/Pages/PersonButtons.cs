using Healthy.Mobile.Core.ViewModels;
using Healthy.Mobile.UI.Controls;

namespace Healthy.Mobile.Patient.Pages;

/// <summary>Choix de la personne : un bouton de sélection par ligne (soi ou un proche).</summary>
internal static class PersonButtons
{
    public static void Build(VerticalStackLayout host, IEnumerable<PersonChoice> persons, Action<PersonChoice> select)
    {
        host.Children.Clear();
        foreach (var person in persons)
        {
            var button = new SelectionButton { Text = person.Name, BindingContext = person, AutomationId = $"Person-{host.Children.Count}" };
            button.Clicked += (_, _) =>
            {
                select(person);
                Mark(host, person);
            };
            host.Children.Add(button);
        }
    }

    public static void Mark(VerticalStackLayout host, PersonChoice? selected)
    {
        foreach (var button in host.Children.OfType<SelectionButton>())
        {
            button.IsChosen = ReferenceEquals(button.BindingContext, selected);
        }
    }
}
