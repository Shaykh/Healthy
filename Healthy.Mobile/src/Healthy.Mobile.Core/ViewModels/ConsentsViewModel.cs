using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Healthy.Mobile.Core.Patients;

namespace Healthy.Mobile.Core.ViewModels;

/// <summary>Texte de consentement en vigueur, à accepter à l'inscription (RG-009).</summary>
public sealed partial class RequirementItem : ObservableObject
{
    /// <summary>Crée l'élément.</summary>
    public RequirementItem(ConsentRequirementModel requirement)
    {
        Kind = requirement.Kind;
        Version = requirement.Version;
        Required = requirement.Required;
        Text = requirement.Text;
    }

    /// <summary>Nature du consentement.</summary>
    public string Kind { get; }

    /// <summary>Version en vigueur du texte.</summary>
    public string Version { get; }

    /// <summary>Vrai si le consentement est obligatoire pour réserver.</summary>
    public bool Required { get; }

    /// <summary>Texte à lire, servi par le serveur.</summary>
    public string Text { get; }

    /// <summary>Clé de ressource du libellé de la nature.</summary>
    public string KindKey => $"consent.kind.{Kind}";

    /// <summary>Vrai si l'utilisateur a coché la case.</summary>
    [ObservableProperty]
    private bool _isAccepted;
}

/// <summary>Consentement affiché dans la liste, avec son action (retirer ou rétablir).</summary>
public sealed record ConsentItem(Guid Id, string Kind, string Version, DateTimeOffset? GrantedAt, bool IsActive, bool CanChange)
{
    /// <summary>Clé de ressource du libellé de la nature.</summary>
    public string KindKey => $"consent.kind.{Kind}";

    /// <summary>Clé de ressource de l'action proposée.</summary>
    public string ActionKey => IsActive ? "consents.revoke" : "consents.restore";

    /// <summary>Clé de ressource de l'état.</summary>
    public string StatusKey => IsActive ? "consents.status.active" : "consents.status.revoked";
}

/// <summary>
/// Écran Consentements (US-005, US-004 c3, D11) : liste, date et version, retrait et rétablissement ; lecture seule pour un aidant.
/// Sert aussi à la seconde étape de l'inscription : les textes de <c>getConsentRequirements</c> sont acceptés puis accordés (<c>terms_of_use</c>,
/// <c>data_processing</c>).
/// </summary>
public sealed partial class ConsentsViewModel : PatientScreenViewModel
{
    private readonly IPatientAccountApi _api;
    private Guid? _patientId;
    private IReadOnlyList<ConsentRequirementModel> _currentRequirements = [];

    [ObservableProperty]
    private bool _isLoading;

    [ObservableProperty]
    private bool _isReadOnly;

    [ObservableProperty]
    private bool _consentsComplete;

    /// <summary>Crée l'écran.</summary>
    public ConsentsViewModel(IPatientAccountApi api)
    {
        _api = api;
        ToggleCommand = new AsyncRelayCommand<ConsentItem>(item => item is null ? Task.CompletedTask : ToggleAsync(item));
        AcceptRequirementsCommand = new AsyncRelayCommand(() => AcceptRequirementsAsync());
    }

    /// <summary>Consentements de la personne.</summary>
    public ObservableCollection<ConsentItem> Items { get; } = [];

    /// <summary>Textes en vigueur à accepter (inscription).</summary>
    public ObservableCollection<RequirementItem> Requirements { get; } = [];

    /// <summary>Retire ou rétablit un consentement.</summary>
    public IAsyncRelayCommand<ConsentItem> ToggleCommand { get; }

    /// <summary>Accorde les consentements obligatoires cochés (inscription).</summary>
    public IAsyncRelayCommand AcceptRequirementsCommand { get; }

    /// <summary>Vrai si la liste est chargée sans erreur et que les consentements obligatoires manquent (RG-009).</summary>
    public bool IsIncomplete => !IsLoading && !HasError && !ConsentsComplete;

    /// <summary>Vrai si tous les textes obligatoires sont cochés.</summary>
    public bool AllRequiredAccepted => Requirements.Count > 0 && Requirements.Where(r => r.Required).All(r => r.IsAccepted);

    /// <summary>Charge la liste des consentements d'une personne (soi si <paramref name="patientId"/> est nul) ; <paramref name="readOnly"/> pour un aidant.</summary>
    public async Task LoadAsync(Guid? patientId = null, bool readOnly = false, CancellationToken cancellationToken = default)
    {
        _patientId = patientId;
        IsReadOnly = readOnly;
        IsLoading = true;
        ClearMessages();
        try
        {
            var consents = await _api.GetConsentsAsync(patientId, cancellationToken);
            if (!consents.IsSuccess)
            {
                Fail(consents.Problem!);
                return;
            }

            var requirements = await _api.GetConsentRequirementsAsync(cancellationToken);
            _currentRequirements = requirements.Value ?? [];
            ConsentsComplete = consents.Value!.ConsentsComplete;
            Items.Clear();
            foreach (var item in consents.Value.Items)
            {
                Items.Add(new ConsentItem(item.Id, item.Kind, item.Version, item.GrantedAt, item.IsActive, !readOnly));
            }
        }
        finally
        {
            IsLoading = false;
            OnPropertyChanged(nameof(IsIncomplete));
        }
    }

    /// <summary>Charge les textes en vigueur (étape de consentements de l'inscription).</summary>
    public async Task LoadRequirementsAsync(CancellationToken cancellationToken = default)
    {
        IsLoading = true;
        ClearMessages();
        try
        {
            var result = await _api.GetConsentRequirementsAsync(cancellationToken);
            if (!result.IsSuccess)
            {
                Fail(result.Problem!);
                return;
            }

            _currentRequirements = result.Value ?? [];
            foreach (var old in Requirements)
            {
                old.PropertyChanged -= OnRequirementChanged;
            }

            Requirements.Clear();
            foreach (var requirement in _currentRequirements)
            {
                var item = new RequirementItem(requirement);
                item.PropertyChanged += OnRequirementChanged;
                Requirements.Add(item);
            }

            OnPropertyChanged(nameof(AllRequiredAccepted));
        }
        finally
        {
            IsLoading = false;
        }
    }

    private void OnRequirementChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e) => OnPropertyChanged(nameof(AllRequiredAccepted));

    /// <summary>Accorde les consentements obligatoires : refusé tant que toutes les cases ne sont pas cochées ; vrai si tout est accordé.</summary>
    public async Task<bool> AcceptRequirementsAsync(CancellationToken cancellationToken = default)
    {
        ClearMessages();
        if (!AllRequiredAccepted)
        {
            FailWith("consents.accept_required");
            return false;
        }

        IsBusy = true;
        try
        {
            foreach (var requirement in Requirements.Where(r => r.IsAccepted))
            {
                var result = await _api.GrantConsentAsync(requirement.Kind, requirement.Version, null, cancellationToken);
                if (!result.IsSuccess)
                {
                    Fail(result.Problem!);
                    return false;
                }
            }

            ConsentsComplete = true;
            return true;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task ToggleAsync(ConsentItem item)
    {
        if (IsReadOnly)
        {
            return;
        }

        ClearMessages();
        IsBusy = true;
        try
        {
            ApiResult result;
            if (item.IsActive)
            {
                result = await _api.RevokeConsentAsync(item.Id);
            }
            else
            {
                var version = _currentRequirements.FirstOrDefault(r => r.Kind == item.Kind)?.Version ?? item.Version;
                result = await _api.GrantConsentAsync(item.Kind, version, _patientId);
            }

            if (!result.IsSuccess)
            {
                Fail(result.Problem!);
                return;
            }

            Succeed(item.IsActive ? "consents.revoked" : "consents.restored");
            await ReloadAsync();
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task ReloadAsync()
    {
        var consents = await _api.GetConsentsAsync(_patientId);
        if (!consents.IsSuccess)
        {
            return;
        }

        ConsentsComplete = consents.Value!.ConsentsComplete;
        Items.Clear();
        foreach (var item in consents.Value.Items)
        {
            Items.Add(new ConsentItem(item.Id, item.Kind, item.Version, item.GrantedAt, item.IsActive, !IsReadOnly));
        }

        OnPropertyChanged(nameof(IsIncomplete));
    }
}
