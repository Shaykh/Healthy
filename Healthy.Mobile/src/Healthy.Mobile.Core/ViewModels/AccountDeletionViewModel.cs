using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Healthy.Mobile.Core.Appointments;
using Healthy.Mobile.Core.Authentication;
using Healthy.Mobile.Core.Patients;

namespace Healthy.Mobile.Core.ViewModels;

/// <summary>
/// Écran « Supprimer mon compte » (US-006, RG-007, D10) : confirmation explicite en deux temps, date d'effet (30 jours), refus motivé
/// (<c>patient.deletion_blocked_by_dependent</c>). Le serveur révoque toutes les sessions : l'application referme aussi la session locale.
/// </summary>
public sealed partial class AccountDeletionViewModel : PatientScreenViewModel
{
    private readonly IPatientAccountApi _api;
    private readonly SessionService _session;
    private readonly IAppointmentApi _appointments;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    private bool _isConfirming;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    [NotifyPropertyChangedFor(nameof(IsRequested))]
    private bool _isDone;

    [ObservableProperty]
    private DateTimeOffset? _effectiveAt;

    /// <summary>Crée l'écran.</summary>
    public AccountDeletionViewModel(IPatientAccountApi api, SessionService session, IAppointmentApi appointments)
    {
        _appointments = appointments;
        _api = api;
        _session = session;
        AskConfirmationCommand = new RelayCommand(AskConfirmation);
        CancelCommand = new RelayCommand(Cancel);
        ConfirmCommand = new AsyncRelayCommand(() => ConfirmAsync());
    }

    /// <summary>Nombre de rendez-vous à venir, les siens et ceux des proches ; <see langword="null"/> tant qu'il n'est pas lu.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasUpcoming))]
    private int? _upcomingCount;

    /// <summary>Vrai si la liste n'a pas pu être lue : on ne dit pas qu'il n'y a aucun rendez-vous.</summary>
    [ObservableProperty]
    private bool _isUpcomingUnknown;

    /// <summary>Vrai s'il reste des rendez-vous à venir (US-006 c2).</summary>
    public bool HasUpcoming => UpcomingCount > 0;

    /// <summary>Lit les rendez-vous à venir ; un échec n'empêche pas la demande de suppression.</summary>
    public async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        var result = await _appointments.ListMineAsync(true, cancellationToken: cancellationToken);
        IsUpcomingUnknown = !result.IsSuccess;
        UpcomingCount = result.IsSuccess ? result.Value!.TotalCount : null;
    }

    /// <summary>Vrai avant toute demande (bouton « Supprimer mon compte » seul).</summary>
    public bool IsIdle => !IsConfirming && !IsDone;

    /// <summary>Vrai une fois la suppression demandée.</summary>
    public bool IsRequested => IsDone;

    /// <summary>Premier temps : affiche la demande de confirmation.</summary>
    public IRelayCommand AskConfirmationCommand { get; }

    /// <summary>Abandonne la demande.</summary>
    public IRelayCommand CancelCommand { get; }

    /// <summary>Second temps : demande la suppression.</summary>
    public IAsyncRelayCommand ConfirmCommand { get; }

    private void AskConfirmation()
    {
        ClearMessages();
        IsConfirming = true;
    }

    private void Cancel()
    {
        ClearMessages();
        IsConfirming = false;
    }

    /// <summary>Demande la suppression ; sans confirmation préalable, rien n'est envoyé. Vrai si la demande est enregistrée.</summary>
    public async Task<bool> ConfirmAsync(CancellationToken cancellationToken = default)
    {
        if (!IsConfirming)
        {
            return false;
        }

        ClearMessages();
        IsBusy = true;
        try
        {
            var result = await _api.RequestAccountDeletionAsync(cancellationToken);
            if (!result.IsSuccess)
            {
                IsConfirming = false;
                Fail(result.Problem!);
                return false;
            }

            EffectiveAt = result.Value!.EffectiveAt;
            IsConfirming = false;
            IsDone = true;
            Succeed("deletion.requested");
            await _session.SignOutAsync(cancellationToken);
            return true;
        }
        finally
        {
            IsBusy = false;
        }
    }
}
