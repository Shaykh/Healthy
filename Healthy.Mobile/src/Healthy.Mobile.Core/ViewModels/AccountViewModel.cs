using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Healthy.Mobile.Core.Api;
using Healthy.Mobile.Core.Authentication;

namespace Healthy.Mobile.Core.ViewModels;

/// <summary>État de l'écran de compte.</summary>
public enum AccountState
{
    /// <summary>Décision de démarrage en cours.</summary>
    Starting,

    /// <summary>Non connecté : connexion par OTP SMS.</summary>
    SignedOut,

    /// <summary>Session de moins de 90 jours : déverrouillage par la biométrie ou le code de l'appareil.</summary>
    Locked,

    /// <summary>Connecté.</summary>
    SignedIn,
}

/// <summary>Message à afficher (la page le traduit) ; <see cref="None"/> si rien à signaler.</summary>
public enum AccountMessage
{
    /// <summary>Aucun message.</summary>
    None,

    /// <summary>Session de 90 jours ou plus, ou révoquée : un nouvel OTP est exigé.</summary>
    SessionExpired,

    /// <summary>La connexion a échoué.</summary>
    SignInFailed,

    /// <summary>Déverrouillage refusé ou annulé.</summary>
    UnlockDenied,

    /// <summary>L'appareil n'a ni biométrie ni verrouillage d'écran.</summary>
    NoDeviceLock,

    /// <summary>Serveur injoignable : réessayer.</summary>
    Unavailable,
}

/// <summary>
/// Écran de compte de l'application Patient (US-001, US-002, D17) : connexion par OTP, déverrouillage biométrique, état connecté
/// (« compte créé, profil à compléter », première réponse de la Gateway) et déconnexion.
/// </summary>
public sealed partial class AccountViewModel : ObservableObject
{
    private readonly SessionService _session;
    private readonly IGatewayHealthChecker _health;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSignedOut))]
    [NotifyPropertyChangedFor(nameof(IsLocked))]
    [NotifyPropertyChangedFor(nameof(IsSignedIn))]
    private AccountState _state = AccountState.Starting;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MessageKey))]
    [NotifyPropertyChangedFor(nameof(HasMessage))]
    private AccountMessage _message;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(GatewayStatusKey))]
    private bool? _gatewayReachable;

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private bool _canViewOffline;

    /// <summary>Crée le modèle de vue.</summary>
    public AccountViewModel(SessionService session, IGatewayHealthChecker health)
    {
        _session = session;
        _health = health;
        SignInCommand = new AsyncRelayCommand(SignInAsync);
        UnlockCommand = new AsyncRelayCommand(UnlockAsync);
        SignOutCommand = new AsyncRelayCommand(SignOutAsync);
    }

    /// <summary>Vrai si l'utilisateur n'est pas connecté et n'a pas de session à déverrouiller.</summary>
    public bool IsSignedOut => State == AccountState.SignedOut;

    /// <summary>Vrai si une session de moins de 90 jours attend le déverrouillage de l'appareil.</summary>
    public bool IsLocked => State == AccountState.Locked;

    /// <summary>Vrai si l'utilisateur est connecté.</summary>
    public bool IsSignedIn => State == AccountState.SignedIn;

    /// <summary>Vrai si un message est à afficher.</summary>
    public bool HasMessage => Message != AccountMessage.None;

    /// <summary>Clé de ressource du message à afficher (vide s'il n'y en a pas).</summary>
    public string MessageKey => Message switch
    {
        AccountMessage.SessionExpired => "account.message.session_expired",
        AccountMessage.SignInFailed => "account.message.signin_failed",
        AccountMessage.UnlockDenied => "account.message.unlock_denied",
        AccountMessage.NoDeviceLock => "account.message.no_device_lock",
        AccountMessage.Unavailable => "account.message.unavailable",
        _ => string.Empty,
    };

    /// <summary>Clé de ressource de l'état de la Gateway (première réponse réelle de l'application, CT-11-016).</summary>
    public string GatewayStatusKey => GatewayReachable switch
    {
        true => "account.gateway.ok",
        false => "account.gateway.ko",
        _ => "account.gateway.pending",
    };

    /// <summary>Connexion par OTP SMS (navigateur du système).</summary>
    public IAsyncRelayCommand SignInCommand { get; }

    /// <summary>Déverrouillage par la biométrie ou le code de l'appareil.</summary>
    public IAsyncRelayCommand UnlockCommand { get; }

    /// <summary>Déconnexion.</summary>
    public IAsyncRelayCommand SignOutCommand { get; }

    /// <summary>
    /// Applique la règle de décision au démarrage (aucun appel réseau ni demande à l'appareil). Sans effet si l'état est déjà établi : la coque est
    /// reconstruite après un changement de langue et ne doit pas redemander le déverrouillage à un utilisateur connecté.
    /// </summary>
    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        if (State != AccountState.Starting)
        {
            return;
        }

        var decision = await _session.DecideAsync(cancellationToken);
        Message = decision == StartupDecision.SessionExpired ? AccountMessage.SessionExpired : AccountMessage.None;
        State = decision == StartupDecision.Unlock ? AccountState.Locked : AccountState.SignedOut;
    }

    private async Task SignInAsync()
    {
        IsBusy = true;
        try
        {
            switch (await _session.SignInAsync())
            {
                case SignInStatus.Succeeded:
                    await EnterSignedInAsync();
                    break;
                case SignInStatus.Failed:
                    Message = AccountMessage.SignInFailed;
                    break;
                default:
                    Message = AccountMessage.None;
                    break;
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task UnlockAsync()
    {
        IsBusy = true;
        try
        {
            switch (await _session.UnlockAsync())
            {
                case UnlockResult.Unlocked:
                    await EnterSignedInAsync();
                    break;
                case UnlockResult.SessionExpired:
                    State = AccountState.SignedOut;
                    Message = AccountMessage.SessionExpired;
                    break;
                case UnlockResult.Denied:
                    Message = AccountMessage.UnlockDenied;
                    break;
                case UnlockResult.NoDeviceLock:
                    Message = AccountMessage.NoDeviceLock;
                    break;
                default:
                    Message = AccountMessage.Unavailable;
                    CanViewOffline = _session.IsDeviceUnlocked;
                    break;
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task SignOutAsync()
    {
        IsBusy = true;
        try
        {
            await _session.SignOutAsync();
            GatewayReachable = null;
            CanViewOffline = false;
            Message = AccountMessage.None;
            State = AccountState.SignedOut;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task EnterSignedInAsync()
    {
        Message = AccountMessage.None;
        State = AccountState.SignedIn;
        CanViewOffline = false;
        GatewayReachable = await _health.CheckAsync();
    }
}
