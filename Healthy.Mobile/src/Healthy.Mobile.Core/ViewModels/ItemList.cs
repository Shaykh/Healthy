using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;

namespace Healthy.Mobile.Core.ViewModels;

/// <summary>
/// Liste observable remplacée <b>en une seule annonce</b> (ANO-17-011). Les pages qui construisent leurs vues par code les reconstruisent toutes à chaque
/// annonce : un ajout élément par élément coûterait 1 + 2 + … + n constructions et figerait l'écran. Remplacer par le même
/// contenu, ou vider une liste déjà vide, n'annonce rien.
/// </summary>
public sealed class ItemList<T> : ObservableCollection<T>
{
    /// <summary>Remplace tout le contenu ; une seule annonce, aucune si le contenu est identique.</summary>
    public void ReplaceWith(IEnumerable<T> items)
    {
        var next = items.ToList();
        if (this.SequenceEqual(next))
        {
            return;
        }

        CheckReentrancy();
        Items.Clear();
        foreach (var item in next)
        {
            Items.Add(item);
        }

        OnPropertyChanged(new PropertyChangedEventArgs(nameof(Count)));
        OnPropertyChanged(new PropertyChangedEventArgs("Item[]"));
        OnCollectionChanged(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
    }

    /// <inheritdoc />
    protected override void ClearItems()
    {
        if (Count > 0)
        {
            base.ClearItems();
        }
    }
}
