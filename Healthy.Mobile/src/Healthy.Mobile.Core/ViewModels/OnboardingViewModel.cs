using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Healthy.Mobile.Core.Patients;

namespace Healthy.Mobile.Core.ViewModels;

/// <summary>Étape de la fin d'inscription.</summary>
public enum OnboardingStep
{
    /// <summary>Saisie du profil.</summary>
    Profile,

    /// <summary>Lecture et acceptation des consentements.</summary>
    Consents,

    /// <summary>Inscription terminée.</summary>
    Done,
}

/// <summary>
/// Fin d'inscription (US-001 c4, RG-003, RG-009, D4, D6) : profil, puis rafraîchissement du jeton jusqu'au claim <c>patient_id</c> (attente bornée à 30 s),
/// puis consentements initiaux (<c>terms_of_use</c> et <c>data_processing</c>). Sans eux, le patient ne peut que rechercher.
/// </summary>
public sealed partial class OnboardingViewModel : PatientScreenViewModel
{
    private readonly PatientIdClaimWaiter _claim;
    private bool _profileSaved;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsProfileStep))]
    [NotifyPropertyChangedFor(nameof(IsConsentsStep))]
    [NotifyPropertyChangedFor(nameof(IsDone))]
    private OnboardingStep _step = OnboardingStep.Profile;

    /// <summary>Crée l'écran.</summary>
    public OnboardingViewModel(ProfileViewModel profile, ConsentsViewModel consents, PatientIdClaimWaiter claim)
    {
        Profile = profile;
        Consents = consents;
        _claim = claim;
        SubmitProfileCommand = new AsyncRelayCommand(() => SubmitProfileAsync());
        SubmitConsentsCommand = new AsyncRelayCommand(() => SubmitConsentsAsync());
    }

    /// <summary>Formulaire du profil (étape 1).</summary>
    public ProfileViewModel Profile { get; }

    /// <summary>Consentements (étape 2).</summary>
    public ConsentsViewModel Consents { get; }

    /// <summary>Valide l'étape 1.</summary>
    public IAsyncRelayCommand SubmitProfileCommand { get; }

    /// <summary>Valide l'étape 2.</summary>
    public IAsyncRelayCommand SubmitConsentsCommand { get; }

    /// <summary>Vrai à l'étape du profil.</summary>
    public bool IsProfileStep => Step == OnboardingStep.Profile;

    /// <summary>Vrai à l'étape des consentements.</summary>
    public bool IsConsentsStep => Step == OnboardingStep.Consents;

    /// <summary>Vrai quand l'inscription est terminée.</summary>
    public bool IsDone => Step == OnboardingStep.Done;

    /// <summary>
    /// Enregistre le profil (<c>patient.underage</c> sous 18 ans : message traduit, l'étape ne change pas), attend le claim <c>patient_id</c>
    /// puis passe aux consentements. Le profil créé n'est pas renvoyé en cas de nouvel essai après un dépassement du délai.
    /// </summary>
    public async Task SubmitProfileAsync(CancellationToken cancellationToken = default)
    {
        ClearMessages();
        IsBusy = true;
        try
        {
            if (!_profileSaved)
            {
                if (!await Profile.SaveAsync(cancellationToken))
                {
                    ErrorKey = Profile.ErrorKey;
                    return;
                }

                _profileSaved = true;
            }

            if (!await _claim.WaitAsync(cancellationToken))
            {
                FailWith("onboarding.token_timeout");
                return;
            }

            await Consents.LoadRequirementsAsync(cancellationToken);
            if (Consents.HasError)
            {
                ErrorKey = Consents.ErrorKey;
                return;
            }

            Step = OnboardingStep.Consents;
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>
    /// Reprend une inscription interrompue : le profil existe déjà, seuls les consentements restent à accorder
    /// (le jeton porte déjà le claim <c>patient_id</c> puisque le compte a pu être lu).
    /// </summary>
    public async Task ResumeAtConsentsAsync(CancellationToken cancellationToken = default)
    {
        ClearMessages();
        IsBusy = true;
        try
        {
            _profileSaved = true;
            await Consents.LoadRequirementsAsync(cancellationToken);
            if (Consents.HasError)
            {
                ErrorKey = Consents.ErrorKey;
                return;
            }

            Step = OnboardingStep.Consents;
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>Accorde les consentements et termine l'inscription.</summary>
    public async Task SubmitConsentsAsync(CancellationToken cancellationToken = default)
    {
        ClearMessages();
        if (await Consents.AcceptRequirementsAsync(cancellationToken))
        {
            Step = OnboardingStep.Done;
            return;
        }

        ErrorKey = Consents.ErrorKey;
    }
}
