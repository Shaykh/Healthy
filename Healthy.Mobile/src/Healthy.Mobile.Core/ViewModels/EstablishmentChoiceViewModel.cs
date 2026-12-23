using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Healthy.Mobile.Core.Directory;
using Healthy.Mobile.Core.Establishments;

namespace Healthy.Mobile.Core.ViewModels;

/// <summary>Un établissement proposé au choix : identifiant, nom affiché et rôles du professionnel.</summary>
public sealed record EstablishmentChoice(Guid Id, string Name, IReadOnlyList<string> Roles);

/// <summary>
/// Choix de l'établissement actif de Seneya Pro (D12) parmi le claim <c>establishments</c>. Le claim ne porte que des identifiants : les noms viennent de la
/// fiche publique de l'établissement ; sans fiche (non publiée, hors connexion), le début de l'identifiant sert de libellé.
/// </summary>
public sealed partial class EstablishmentChoiceViewModel : ObservableObject
{
    private readonly IActiveEstablishment _establishment;
    private int _loadGeneration;
    private readonly IDirectoryApi _directory;

    [ObservableProperty] private bool _needsChoice;
    [ObservableProperty] private bool _hasNoEstablishment;
    [ObservableProperty] private string _currentName = string.Empty;

    /// <summary>Crée l'écran.</summary>
    public EstablishmentChoiceViewModel(IActiveEstablishment establishment, IDirectoryApi directory)
    {
        _establishment = establishment;
        _directory = directory;
    }

    /// <summary>Établissements du professionnel.</summary>
    public ObservableCollection<EstablishmentChoice> Choices { get; } = [];

    /// <summary>Lit le claim et résout les noms.</summary>
    public async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        // Deux chargements peuvent se chevaucher (page et changement d'état de la session au déverrouillage) : chacun construit sa liste à part,
        // seul le plus récent la publie (ANO-15-012).
        var load = ++_loadGeneration;
        var choices = new List<EstablishmentChoice>();
        foreach (var membership in _establishment.Memberships)
        {
            var profile = await _directory.GetEstablishmentAsync(membership.Id, cancellationToken);
            var name = profile.IsSuccess && !string.IsNullOrWhiteSpace(profile.Value!.Name) ? profile.Value.Name : membership.Id.ToString("N")[..8];
            choices.Add(new EstablishmentChoice(membership.Id, name, membership.Roles));
        }

        if (load != _loadGeneration)
        {
            return;
        }

        Choices.Clear();
        foreach (var choice in choices)
        {
            Choices.Add(choice);
        }

        HasNoEstablishment = Choices.Count == 0;
        Refresh();
    }

    /// <summary>Choisit et mémorise l'établissement actif.</summary>
    public void Select(Guid establishmentId)
    {
        _establishment.Select(establishmentId);
        Refresh();
    }

    private void Refresh()
    {
        NeedsChoice = Choices.Count > 0 && _establishment.CurrentId is null;
        CurrentName = Choices.FirstOrDefault(c => c.Id == _establishment.CurrentId)?.Name ?? string.Empty;
    }
}
