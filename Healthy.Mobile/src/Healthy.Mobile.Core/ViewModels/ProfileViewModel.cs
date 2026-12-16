using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Healthy.Mobile.Core.Patients;

namespace Healthy.Mobile.Core.ViewModels;

/// <summary>
/// Écran Profil (US-003, D11) : identité, adresse, commune, contact d'urgence et couverture déclarative « non vérifiée » (RG-006).
/// Bandeau « profil incomplet » (<c>missingFields</c>, RG-005), bandeau de suppression en cours et bandeau « suppression annulée »
/// affiché une seule fois par date (D10). Sert aussi à la première étape de l'inscription (<see cref="NeedsRegistration"/>).
/// </summary>
public sealed partial class ProfileViewModel : PatientScreenViewModel
{
    /// <summary>Valeurs de genre proposées (clés de ressource <c>gender.&lt;valeur&gt;</c>).</summary>
    public static readonly System.Collections.ObjectModel.ReadOnlyCollection<string> Genders = new[] { "female", "male" }.AsReadOnly();

    /// <summary>Types de couverture proposés, <c>none</c> pour aucune (clés <c>coverage.kind.&lt;valeur&gt;</c>).</summary>
    public static readonly System.Collections.ObjectModel.ReadOnlyCollection<string> CoverageKinds = new[] { "none", "cmu", "insurance" }.AsReadOnly();

    private readonly IPatientAccountApi _api;
    private readonly IDeletionBannerStore _banner;

    [ObservableProperty]
    private bool _isLoading;

    [ObservableProperty]
    private bool _needsRegistration;

    [ObservableProperty]
    private string _firstName = string.Empty;

    [ObservableProperty]
    private string _lastName = string.Empty;

    [ObservableProperty]
    private DateTime _dateOfBirth = DateTime.Today.AddYears(-30);

    [ObservableProperty]
    private bool _dateOfBirthSet;

    [ObservableProperty]
    private string _gender = string.Empty;

    [ObservableProperty]
    private string _email = string.Empty;

    [ObservableProperty]
    private string _address = string.Empty;

    [ObservableProperty]
    private CommuneModel? _selectedCommune;

    [ObservableProperty]
    private string _emergencyName = string.Empty;

    [ObservableProperty]
    private string _emergencyPhone = string.Empty;

    [ObservableProperty]
    private string _coverageKind = "none";

    [ObservableProperty]
    private string _coverageNumber = string.Empty;

    [ObservableProperty]
    private string _insurerCode = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCoverage))]
    [NotifyPropertyChangedFor(nameof(CoverageUnverifiedKey))]
    private bool _hasDeclaredCoverage;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMissingFields))]
    private IReadOnlyList<string> _missingFieldKeys = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasAccountPhone))]
    private string _accountPhone = string.Empty;

    [ObservableProperty]
    private bool _isDeletionPending;

    [ObservableProperty]
    private DateTimeOffset? _deletionEffectiveAt;

    [ObservableProperty]
    private DateTimeOffset? _deletionCancelledAt;

    [ObservableProperty]
    private bool _showDeletionCancelled;

    /// <summary>Crée l'écran.</summary>
    public ProfileViewModel(IPatientAccountApi api, IDeletionBannerStore banner)
    {
        _api = api;
        _banner = banner;
        SaveCommand = new AsyncRelayCommand(() => SaveAsync());
    }

    /// <summary>Communes du référentiel de Directory (liste vide si le référentiel est indisponible : la commune reste facultative).</summary>
    public ObservableCollection<CommuneModel> Communes { get; } = [];

    /// <summary>Enregistre le profil.</summary>
    public IAsyncRelayCommand SaveCommand { get; }

    /// <summary>Vrai si le téléphone du compte est connu (lecture seule : il ne se change que par OTP ou par le support, D6).</summary>
    public bool HasAccountPhone => AccountPhone.Length > 0;

    /// <summary>Vrai si le bandeau « profil incomplet » est à afficher.</summary>
    public bool HasMissingFields => MissingFieldKeys.Count > 0;

    /// <summary>Vrai si une couverture est déclarée.</summary>
    public bool HasCoverage => HasDeclaredCoverage;

    /// <summary>Clé de la mention de la couverture : toujours « non vérifiée » au MVP (RG-006).</summary>
    public string CoverageUnverifiedKey => HasDeclaredCoverage ? "profile.coverage.unverified" : string.Empty;

    /// <summary>Vrai si le type de couverture exige un numéro.</summary>
    public bool CoverageNeedsNumber => CoverageKind != "none";

    /// <summary>Vrai si le type de couverture est l'assurance (code de l'assureur).</summary>
    public bool CoverageIsInsurance => CoverageKind == "insurance";

    partial void OnCoverageKindChanged(string value)
    {
        OnPropertyChanged(nameof(CoverageNeedsNumber));
        OnPropertyChanged(nameof(CoverageIsInsurance));
    }

    partial void OnDateOfBirthChanged(DateTime value) => DateOfBirthSet = true;

    /// <summary>Charge le profil et le référentiel des communes ; un <c>404</c> signale un compte dont le profil n'est pas encore créé.</summary>
    public async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        IsLoading = true;
        ClearMessages();
        try
        {
            var profileTask = _api.GetProfileAsync(cancellationToken);
            var communesTask = _api.ListCommunesAsync(cancellationToken);
            var profile = await profileTask;
            var communes = await communesTask;

            Communes.Clear();
            foreach (var commune in communes.Value ?? [])
            {
                Communes.Add(commune);
            }

            if (profile.IsSuccess && profile.Value is not null)
            {
                NeedsRegistration = false;
                Apply(profile.Value);
            }
            else if (profile.Problem is { Status: 404 })
            {
                NeedsRegistration = true;
            }
            else if (profile.Problem is not null)
            {
                Fail(profile.Problem);
            }
        }
        finally
        {
            IsLoading = false;
        }
    }

    /// <summary>Valide puis enregistre le profil ; vrai si le profil a été enregistré (création au premier appel).</summary>
    public async Task<bool> SaveAsync(CancellationToken cancellationToken = default)
    {
        ClearMessages();
        var invalid = Validate();
        if (invalid is not null)
        {
            FailWith(invalid);
            return false;
        }

        IsBusy = true;
        try
        {
            var result = await _api.SaveProfileAsync(ToForm(), cancellationToken);
            if (!result.IsSuccess)
            {
                Fail(result.Problem!);
                return false;
            }

            NeedsRegistration = false;
            Apply(result.Value!);
            Succeed("profile.saved");
            return true;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private string? Validate()
    {
        if (string.IsNullOrWhiteSpace(FirstName) || string.IsNullOrWhiteSpace(LastName))
        {
            return "validation.name_required";
        }

        if (!DateOfBirthSet)
        {
            return "validation.birthdate_required";
        }

        if (string.IsNullOrWhiteSpace(Gender))
        {
            return "validation.gender_required";
        }

        if (!string.IsNullOrWhiteSpace(EmergencyPhone) && !PhoneFormat.IsValid(EmergencyPhone))
        {
            return "validation.phone_format";
        }

        if (CoverageNeedsNumber && string.IsNullOrWhiteSpace(CoverageNumber))
        {
            return "validation.coverage_number_required";
        }

        return null;
    }

    private PatientProfileForm ToForm()
    {
        IReadOnlyList<CoverageModel> coverages = CoverageNeedsNumber
            ? [new CoverageModel(CoverageKind, CoverageNumber.Trim(), CoverageIsInsurance ? NullIfEmpty(InsurerCode) : null, null, false)]
            : [];
        var emergency = string.IsNullOrWhiteSpace(EmergencyName) && string.IsNullOrWhiteSpace(EmergencyPhone)
            ? null
            : new EmergencyContactModel(NullIfEmpty(EmergencyName), NullIfEmpty(EmergencyPhone));
        return new PatientProfileForm(
            FirstName.Trim(),
            LastName.Trim(),
            DateOnly.FromDateTime(DateOfBirth),
            Gender,
            NullIfEmpty(Email),
            NullIfEmpty(Address),
            SelectedCommune?.Code,
            emergency,
            coverages);
    }

    private void Apply(PatientProfileModel profile)
    {
        FirstName = profile.FirstName ?? string.Empty;
        LastName = profile.LastName ?? string.Empty;
        if (profile.DateOfBirth is { } birth)
        {
            DateOfBirth = birth.ToDateTime(TimeOnly.MinValue);
            DateOfBirthSet = true;
        }

        Gender = profile.Gender ?? string.Empty;
        Email = profile.Email ?? string.Empty;
        Address = profile.Address ?? string.Empty;
        SelectedCommune = Communes.FirstOrDefault(c => c.Code == profile.CommuneCode);
        EmergencyName = profile.EmergencyContact?.Name ?? string.Empty;
        EmergencyPhone = profile.EmergencyContact?.Phone ?? string.Empty;
        var coverage = profile.Coverages.FirstOrDefault();
        HasDeclaredCoverage = coverage is not null;
        CoverageKind = coverage?.Kind is { Length: > 0 } kind ? kind : "none";
        CoverageNumber = coverage?.Number ?? string.Empty;
        InsurerCode = coverage?.InsurerCode ?? string.Empty;
        AccountPhone = profile.Phone ?? string.Empty;
        MissingFieldKeys = profile.MissingFields.Select(f => $"profile.field.{f}").ToList();
        IsDeletionPending = profile.IsDeletionPending;
        DeletionEffectiveAt = profile.DeletionEffectiveAt;
        DeletionCancelledAt = profile.DeletionCancelledAt;
        if (profile.DeletionCancelledAt is { } cancelled && cancelled != _banner.LastShownCancelledAt)
        {
            ShowDeletionCancelled = true;
            _banner.MarkShown(cancelled);
        }
        else
        {
            ShowDeletionCancelled = false;
        }
    }

    private static string? NullIfEmpty(string value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
