using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Healthy.Mobile.Core.Patients;

namespace Healthy.Mobile.Core.ViewModels;

/// <summary>Proche affiché dans la liste.</summary>
public sealed record DependentItem(PatientProfileModel Profile)
{
    /// <summary>Identifiant du proche.</summary>
    public Guid Id => Profile.Id ?? Guid.Empty;

    /// <summary>Nom affiché.</summary>
    public string DisplayName => $"{Profile.FirstName} {Profile.LastName}".Trim();

    /// <summary>Relation avec l'appelant (clé <c>relationship.&lt;valeur&gt;</c> si connue, sinon la valeur saisie).</summary>
    public string Relationship => Profile.Relationship ?? string.Empty;

    /// <summary>Clé de ressource du rôle : représentant légal ou aidant.</summary>
    public string RoleKey => Profile.LegalRepresentative == false ? "dependents.role.caregiver" : "dependents.role.legal";

    /// <summary>Vrai si l'appelant peut modifier ce proche (le représentant légal seulement ; un aidant lit).</summary>
    public bool CanEdit => Profile.LegalRepresentative != false;

    /// <summary>Vrai quand le proche a déjà deux responsables (RG-004) : l'ajout d'un second responsable n'est plus possible.</summary>
    public bool GuardianLimitReached => Profile.Guardians.Count >= MaxGuardians;

    /// <summary>Vrai si l'appelant peut ajouter un second responsable (représentant légal, moins de deux responsables).</summary>
    public bool CanAddGuardian => CanEdit && !GuardianLimitReached;

    /// <summary>Vrai si l'explication « deux responsables » doit être affichée (représentant légal dont l'ajout est refusé).</summary>
    public bool ShowGuardianLimitHint => CanEdit && GuardianLimitReached;

    /// <summary>Responsables du proche, pour le détail.</summary>
    public IReadOnlyList<DependentGuardianItem> Guardians => Profile.Guardians.Select(g => new DependentGuardianItem(g)).ToList();

    private const int MaxGuardians = 2;
}

/// <summary>Responsable affiché dans le détail d'un proche.</summary>
public sealed record DependentGuardianItem(DependentGuardianModel Guardian)
{
    /// <summary>Nom affiché (remplacé par « Vous » à l'écran quand <see cref="IsSelf"/> est vrai).</summary>
    public string DisplayName => $"{Guardian.FirstName} {Guardian.LastName}".Trim();

    /// <summary>Vrai quand ce responsable est l'appelant.</summary>
    public bool IsSelf => Guardian.Self;

    /// <summary>Vrai pour un autre responsable (nom affiché tel quel).</summary>
    public bool IsOther => !Guardian.Self;

    /// <summary>Clé de ressource du rôle : représentant légal ou aidant.</summary>
    public string RoleKey => Guardian.LegalRepresentative ? "dependents.role.legal" : "dependents.role.caregiver";
}

/// <summary>
/// Écran Proches (US-004, D3, D11) : liste avec la relation, ajout, modification, retrait de son propre lien et second responsable désigné par le numéro
/// d'un compte existant. Le formulaire n'est affiché qu'à la demande (leçon RCT-12-03) ; les messages restent visibles sans défilement.
/// </summary>
public sealed partial class DependentsViewModel : PatientScreenViewModel
{
    /// <summary>Relations proposées (clés <c>relationship.&lt;valeur&gt;</c>).</summary>
    public static readonly System.Collections.ObjectModel.ReadOnlyCollection<string> Relationships = new[] { "child", "parent", "spouse", "other" }.AsReadOnly();

    private readonly IPatientAccountApi _api;
    private Guid? _editingId;

    [ObservableProperty]
    private bool _isLoading;

    [ObservableProperty]
    private bool _isFormVisible;

    [ObservableProperty]
    private string _firstName = string.Empty;

    [ObservableProperty]
    private string _lastName = string.Empty;

    [ObservableProperty]
    private DateTime _dateOfBirth = DateTime.Today.AddYears(-5);

    [ObservableProperty]
    private bool _dateOfBirthSet;

    [ObservableProperty]
    private string _gender = string.Empty;

    [ObservableProperty]
    private string _relationship = string.Empty;

    [ObservableProperty]
    private bool _isLegalRepresentative = true;

    [ObservableProperty]
    private DependentItem? _pendingRemoval;

    [ObservableProperty]
    private DependentItem? _guardianTarget;

    [ObservableProperty]
    private DependentItem? _detailTarget;

    [ObservableProperty]
    private string _guardianPhone = string.Empty;

    [ObservableProperty]
    private bool _guardianIsLegalRepresentative = true;

    /// <summary>Crée l'écran.</summary>
    public DependentsViewModel(IPatientAccountApi api)
    {
        _api = api;
        SaveCommand = new AsyncRelayCommand(() => SaveAsync());
        ConfirmRemovalCommand = new AsyncRelayCommand(() => ConfirmRemovalAsync());
        SaveGuardianCommand = new AsyncRelayCommand(() => SaveGuardianAsync());
    }

    /// <summary>Proche à ouvrir au prochain chargement (réservation refusée pour profil incomplet) ; consommé une seule fois.</summary>
    public Guid? RequestedDependentId { get; set; }

    /// <summary>Proches de l'appelant.</summary>
    public ObservableCollection<DependentItem> Items { get; } = [];

    /// <summary>Vrai si la liste est vide (état vide).</summary>
    public bool IsEmpty => !IsLoading && Items.Count == 0 && !HasError;

    /// <summary>Vrai si le formulaire modifie un proche existant.</summary>
    public bool IsEditing => _editingId is not null;

    /// <summary>Vrai si une confirmation de retrait est demandée.</summary>
    public bool IsRemovalPending => PendingRemoval is not null;

    /// <summary>Vrai si le détail d'un proche est affiché (EVO-13-001).</summary>
    public bool IsDetailVisible => DetailTarget is not null;

    /// <summary>Vrai si le formulaire du second responsable est affiché.</summary>
    public bool IsGuardianFormVisible => GuardianTarget is not null;

    /// <summary>Enregistre le proche (ajout ou modification).</summary>
    public IAsyncRelayCommand SaveCommand { get; }

    /// <summary>Confirme le retrait du lien.</summary>
    public IAsyncRelayCommand ConfirmRemovalCommand { get; }

    /// <summary>Ajoute le second responsable.</summary>
    public IAsyncRelayCommand SaveGuardianCommand { get; }

    partial void OnDateOfBirthChanged(DateTime value) => DateOfBirthSet = true;

    partial void OnPendingRemovalChanged(DependentItem? value) => OnPropertyChanged(nameof(IsRemovalPending));

    partial void OnDetailTargetChanged(DependentItem? value) => OnPropertyChanged(nameof(IsDetailVisible));

    partial void OnGuardianTargetChanged(DependentItem? value) => OnPropertyChanged(nameof(IsGuardianFormVisible));

    /// <summary>Charge la liste des proches.</summary>
    public async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        IsLoading = true;
        ClearMessages();
        try
        {
            var result = await _api.ListDependentsAsync(cancellationToken);
            Items.Clear();
            DetailTarget = null;
            if (!result.IsSuccess)
            {
                Fail(result.Problem!);
                return;
            }

            foreach (var profile in result.Value ?? [])
            {
                Items.Add(new DependentItem(profile));
            }

            OpenRequested();
        }
        finally
        {
            IsLoading = false;
            OnPropertyChanged(nameof(IsEmpty));
        }
    }

    /// <summary>Ouvre la fiche demandée : à modifier pour un représentant légal, en lecture pour un aidant.</summary>
    private void OpenRequested()
    {
        var item = Items.FirstOrDefault(i => i.Id == RequestedDependentId);
        RequestedDependentId = null;
        if (item is null)
        {
            return;
        }

        if (item.CanEdit)
        {
            Edit(item);
        }
        else
        {
            ShowDetail(item);
        }
    }

    /// <summary>Affiche le formulaire d'ajout, vide.</summary>
    [RelayCommand]
    private void ShowAdd()
    {
        ClearMessages();
        _editingId = null;
        FirstName = string.Empty;
        LastName = string.Empty;
        DateOfBirth = DateTime.Today.AddYears(-5);
        DateOfBirthSet = false;
        Gender = string.Empty;
        Relationship = string.Empty;
        IsLegalRepresentative = true;
        IsFormVisible = true;
        OnPropertyChanged(nameof(IsEditing));
    }

    /// <summary>Affiche le formulaire de modification d'un proche (représentant légal seulement).</summary>
    [RelayCommand]
    private void Edit(DependentItem? item)
    {
        if (item is null || !item.CanEdit)
        {
            return;
        }

        ClearMessages();
        _editingId = item.Id;
        FirstName = item.Profile.FirstName ?? string.Empty;
        LastName = item.Profile.LastName ?? string.Empty;
        if (item.Profile.DateOfBirth is { } birth)
        {
            DateOfBirth = birth.ToDateTime(TimeOnly.MinValue);
            DateOfBirthSet = true;
        }

        Gender = item.Profile.Gender ?? string.Empty;
        Relationship = item.Profile.Relationship ?? string.Empty;
        IsLegalRepresentative = item.Profile.LegalRepresentative ?? true;
        IsFormVisible = true;
        OnPropertyChanged(nameof(IsEditing));
    }

    /// <summary>Ferme le formulaire sans enregistrer.</summary>
    [RelayCommand]
    private void CancelForm()
    {
        IsFormVisible = false;
        GuardianTarget = null;
        PendingRemoval = null;
        ClearMessages();
    }

    /// <summary>Demande la confirmation du retrait d'un proche.</summary>
    [RelayCommand]
    private void RequestRemoval(DependentItem? item)
    {
        ClearMessages();
        PendingRemoval = item;
    }

    /// <summary>Annule la demande de retrait.</summary>
    [RelayCommand]
    private void CancelRemoval() => PendingRemoval = null;

    /// <summary>Affiche le détail d'un proche : identité, relation, rôle de l'appelant et responsables.</summary>
    [RelayCommand]
    private void ShowDetail(DependentItem? item)
    {
        if (item is null)
        {
            return;
        }

        ClearMessages();
        DetailTarget = item;
    }

    /// <summary>Referme le détail.</summary>
    [RelayCommand]
    private void CloseDetail() => DetailTarget = null;

    private static bool CanShowGuardianForm(DependentItem? item) => item?.CanAddGuardian == true;

    /// <summary>Affiche le formulaire du second responsable d'un proche (non exécutable à deux responsables).</summary>
    [RelayCommand(CanExecute = nameof(CanShowGuardianForm))]
    private void ShowGuardianForm(DependentItem? item)
    {
        if (item is not { CanAddGuardian: true })
        {
            return;
        }

        ClearMessages();
        GuardianPhone = string.Empty;
        GuardianIsLegalRepresentative = true;
        GuardianTarget = item;
    }

    /// <summary>Valide puis enregistre le proche ; vrai si l'enregistrement a réussi.</summary>
    public async Task<bool> SaveAsync(CancellationToken cancellationToken = default)
    {
        ClearMessages();
        if (string.IsNullOrWhiteSpace(FirstName) || string.IsNullOrWhiteSpace(LastName))
        {
            FailWith("validation.name_required");
            return false;
        }

        if (!DateOfBirthSet)
        {
            FailWith("validation.birthdate_required");
            return false;
        }

        if (string.IsNullOrWhiteSpace(Relationship))
        {
            FailWith("validation.relationship_required");
            return false;
        }

        var form = new DependentForm(
            FirstName.Trim(),
            LastName.Trim(),
            DateOnly.FromDateTime(DateOfBirth),
            string.IsNullOrWhiteSpace(Gender) ? null : Gender,
            Relationship,
            IsLegalRepresentative);
        IsBusy = true;
        try
        {
            var result = _editingId is { } id
                ? await _api.UpdateDependentAsync(id, form, cancellationToken)
                : await _api.AddDependentAsync(form, cancellationToken);
            if (!result.IsSuccess)
            {
                Fail(result.Problem!);
                return false;
            }

            var updated = _editingId is not null;
            IsFormVisible = false;
            _editingId = null;
            OnPropertyChanged(nameof(IsEditing));
            await LoadAsync(cancellationToken);
            Succeed(updated ? "dependents.updated" : "dependents.added");
            return true;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task ConfirmRemovalAsync()
    {
        if (PendingRemoval is not { } item)
        {
            return;
        }

        IsBusy = true;
        try
        {
            ClearMessages();
            var result = await _api.RemoveDependentAsync(item.Id);
            PendingRemoval = null;
            if (!result.IsSuccess)
            {
                Fail(result.Problem!);
                return;
            }

            await LoadAsync();
            Succeed("dependents.removed");
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task SaveGuardianAsync()
    {
        if (GuardianTarget is not { } item)
        {
            return;
        }

        ClearMessages();
        if (!PhoneFormat.IsValid(GuardianPhone))
        {
            FailWith("validation.phone_format");
            return;
        }

        IsBusy = true;
        try
        {
            var result = await _api.AddGuardianAsync(item.Id, GuardianPhone.Trim(), GuardianIsLegalRepresentative);
            if (!result.IsSuccess)
            {
                Fail(result.Problem!);
                return;
            }

            GuardianTarget = null;
            Succeed("dependents.guardian_added");
        }
        finally
        {
            IsBusy = false;
        }
    }
}
