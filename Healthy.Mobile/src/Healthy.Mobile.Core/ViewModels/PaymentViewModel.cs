using System.Collections.ObjectModel;
using System.Text.RegularExpressions;
using CommunityToolkit.Mvvm.ComponentModel;
using Healthy.Mobile.Core.Appointments;
using Healthy.Mobile.Core.Authentication;
using Healthy.Mobile.Core.Directory;
using Healthy.Mobile.Core.Patients;
using Healthy.Mobile.Core.Payments;

namespace Healthy.Mobile.Core.ViewModels;

/// <summary>État de l'écran de paiement, toujours déduit de ce que le serveur vient de rendre.</summary>
public enum PaymentScreenState
{
    /// <summary>Rien n'a encore été lu.</summary>
    Unknown,

    /// <summary>Le patient peut payer (premier essai ou nouvel essai après un échec).</summary>
    Ready,

    /// <summary>Un paiement attend la réponse de l'agrégateur.</summary>
    Waiting,

    /// <summary>Paiement reçu, rendez-vous pas encore confirmé.</summary>
    Received,

    /// <summary>Rendez-vous confirmé.</summary>
    Confirmed,

    /// <summary>Délai de paiement dépassé.</summary>
    Expired,

    /// <summary>Paiement encaissé après le délai : la confirmation ou le remboursement est attendu.</summary>
    LatePaid,

    /// <summary>Plus rien à payer (rendez-vous annulé ou dans un autre état).</summary>
    Closed,
}

/// <summary>
/// Paiement en ligne d'un rendez-vous (US-060, US-063), à une adresse propre au rendez-vous : rouvert, l'écran relit l'état réel. Réussite et
/// confirmation ne sont annoncées que sur la réponse du serveur. Le compte à rebours part des secondes restantes rendues par le serveur, mesurées sur
/// une horloge monotone. Le numéro payeur n'est gardé qu'en mémoire, le temps d'une tentative d'issue inconnue : jamais sur l'appareil.
/// </summary>
public sealed partial class PaymentViewModel : PatientScreenViewModel
{
    private const string OfflineKey = "payment.offline";
    private const string NotReadyCode = "payment.appointment_not_ready";

    /// <summary>Nombre d'essais quand le service de paiement ne connaît pas encore le rendez-vous.</summary>
    public const int NotReadyAttempts = 5;

    /// <summary>
    /// Écart avec le serveur, en secondes, en deçà duquel le compte à rebours affiché n'est pas recalé : arrondi, trajet, ou horloge du serveur recalée
    /// par à-coups, qui le feraient sauter ou reculer (ANO-17-012). L'échéance reste décidée par le serveur.
    /// </summary>
    private const int ToleratedDrift = 5;

    private static readonly TimeSpan NotReadyDelay = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan PollEvery = TimeSpan.FromSeconds(3);

    private readonly IAppointmentApi _appointments;
    private readonly IPaymentApi _payments;
    private readonly IAccessTokenSource _tokens;
    private readonly IExternalBrowser _browser;
    private readonly TimeProvider _clock;
    private readonly Func<TimeSpan, Task> _delay;
    private Guid _appointmentId;
    private Attempt? _attempt;
    private int? _holdSeconds;
    private long _readAt;
    private long _polledAt;
    private bool _reading;
    private string? _redirectUrl;
    private bool _deadlineChecked;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanPay))]
    [NotifyPropertyChangedFor(nameof(CanOpenPaymentPage))]
    [NotifyPropertyChangedFor(nameof(IsAmountDue))]
    private PaymentScreenState _state;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanPay))]
    [NotifyPropertyChangedFor(nameof(CanOpenPaymentPage))]
    private bool _isOffline;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanPay))]
    [NotifyPropertyChangedFor(nameof(IsMobileMoney))]
    private string? _selectedChannel;
    [ObservableProperty] private string _payerPhone = string.Empty;
    [ObservableProperty] private AppointmentModel? _appointment;
    [ObservableProperty] private PaymentModel? _payment;
    [ObservableProperty] private int? _remainingSeconds;
    [ObservableProperty] private string _failureKey = string.Empty;

    /// <summary>Crée l'écran ; l'horloge et l'attente sont injectées pour les tests.</summary>
    public PaymentViewModel(IAppointmentApi appointments, IPaymentApi payments, IAccessTokenSource tokens, IExternalBrowser browser,
        TimeProvider? clock = null, Func<TimeSpan, Task>? delay = null)
    {
        _appointments = appointments;
        _payments = payments;
        _tokens = tokens;
        _browser = browser;
        _clock = clock ?? TimeProvider.System;
        _delay = delay ?? (span => Task.Delay(span, _clock));
        PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(IsBusy))
            {
                OnPropertyChanged(nameof(CanPay));
            }
        };
    }

    /// <summary>Canaux proposés.</summary>
    public ObservableCollection<string> Channels { get; } = new(PaymentChannels.All);

    /// <summary>Vrai si le canal choisi demande un numéro (tout sauf la carte).</summary>
    public bool IsMobileMoney => SelectedChannel is not null and not PaymentChannels.Card;

    /// <summary>Vrai si le montant reste à payer ; ensuite (payé, annulé, expiré), il n'est plus annoncé « à payer ».</summary>
    public bool IsAmountDue => State is PaymentScreenState.Ready or PaymentScreenState.Waiting;

    /// <summary>Vrai si le paiement peut être demandé.</summary>
    public bool CanPay => State == PaymentScreenState.Ready && SelectedChannel is not null && !IsOffline && !IsBusy;

    /// <summary>Vrai si la page de l'agrégateur peut être (r)ouverte.</summary>
    public bool CanOpenPaymentPage => State == PaymentScreenState.Waiting && !IsOffline && _redirectUrl is not null;

    /// <summary>Charge ou recharge l'écran du rendez-vous.</summary>
    public async Task LoadAsync(Guid appointmentId)
    {
        if (appointmentId != _appointmentId)
        {
            _appointmentId = appointmentId;
            _attempt = null;
            _deadlineChecked = false;
            _holdSeconds = null;
            _redirectUrl = null;
            Appointment = null;
            Payment = null;
            SelectedChannel = null;
            PayerPhone = string.Empty;
            FailureKey = string.Empty;
            RemainingSeconds = null;
            IsOffline = false;
            State = PaymentScreenState.Unknown;
        }

        ClearMessages();
        IsBusy = true;
        try
        {
            await ReadAsync();
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>Choisit l'opérateur.</summary>
    public void SelectChannel(string channel)
    {
        SelectedChannel = channel;
        ClearMessages();
    }

    /// <summary>
    /// Appelé plusieurs fois par seconde par la page : avance le compte à rebours, même pendant un échange avec le serveur, et relit l'état du serveur toutes les trois secondes tant qu'une réponse est
    /// attendue ou que la connexion manque, et une fois à l'échéance.
    /// </summary>
    public async Task TickAsync()
    {
        UpdateRemaining();
        if (_appointmentId == Guid.Empty || IsBusy || _reading)
        {
            return;
        }

        var deadline = RemainingSeconds == 0 && !_deadlineChecked;
        var waiting = State is PaymentScreenState.Waiting or PaymentScreenState.Received or PaymentScreenState.LatePaid || IsOffline
            || (State == PaymentScreenState.Expired && Payment?.IsOpen == true)
            || (RemainingSeconds == 0 && State == PaymentScreenState.Ready);
        if (deadline || (waiting && _clock.GetElapsedTime(_polledAt) >= PollEvery))
        {
            _deadlineChecked |= deadline;
            await ReadAsync();
        }
    }

    /// <summary>
    /// Demande le paiement. La clé et le corps sont gardés seulement si l'issue est inconnue (coupure, 5xx, 401, 429, demande en cours) ; après un refus
    /// traité, l'essai suivant prend une nouvelle clé, sinon le serveur rejouerait le refus.
    /// </summary>
    public async Task PayAsync()
    {
        if (!CanPay)
        {
            return;
        }

        ClearMessages();
        var channel = SelectedChannel!;
        string? phone = null;
        if (channel != PaymentChannels.Card)
        {
            phone = PayerPhone.Replace(" ", string.Empty, StringComparison.Ordinal).Trim();
            if (!Msisdn().IsMatch(phone))
            {
                FailWith("payment.invalid_phone");
                return;
            }
        }

        var appointmentId = _appointmentId;
        IsBusy = true;
        try
        {
            for (var attempt = 1; ; attempt++)
            {
                if (_attempt is null || _attempt.Channel != channel || _attempt.Phone != phone)
                {
                    _attempt = new Attempt(channel, phone, Guid.NewGuid());
                }

                var result = await _payments.InitiateAsync(appointmentId, channel, phone, _attempt.Key);
                if (appointmentId != _appointmentId)
                {
                    return;
                }

                var problem = result.Problem;
                if (problem is null)
                {
                    _attempt = null;
                    PayerPhone = string.Empty;
                    FailureKey = string.Empty;
                    var payment = result.Value!;
                    await ReadAsync();
                    if (payment.IsOpen && channel == PaymentChannels.Card && CanOpenPaymentPage)
                    {
                        await OpenPaymentPageAsync();
                    }

                    return;
                }

                if (IsUnknownOutcome(problem))
                {
                    if (problem.IsConnectivity())
                    {
                        IsOffline = true;
                        FailWith(OfflineKey);
                    }
                    else
                    {
                        Fail(problem);
                    }

                    return;
                }

                _attempt = null;
                if (problem.Code != NotReadyCode || attempt >= NotReadyAttempts)
                {
                    // Le refus dit souvent que l'état a changé (déjà payé, déjà en cours, retenue échue) : on le relit avant de l'afficher.
                    await ReadAsync();
                    Fail(problem);
                    return;
                }

                await _delay(NotReadyDelay);
                if (appointmentId != _appointmentId)
                {
                    return;
                }
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>Ouvre la page de l'agrégateur dans le navigateur du système ; le retour ne vaut jamais preuve.</summary>
    public async Task OpenPaymentPageAsync()
    {
        if (CanOpenPaymentPage
            && Uri.TryCreate(_redirectUrl, UriKind.Absolute, out var address)
            && (address.Scheme == Uri.UriSchemeHttps || address.Scheme == Uri.UriSchemeHttp))
        {
            await _browser.OpenAsync(address);
        }
    }

    private static bool IsUnknownOutcome(Api.ApiProblem problem) =>
        problem.IsConnectivity() || problem.Status is not (>= 400 and < 500) || problem.Status is 401 or 429 || problem.Code == "idempotency.in_progress";

    private async Task ReadAsync()
    {
        _reading = true;
        var appointmentId = _appointmentId;
        try
        {
            _polledAt = _clock.GetTimestamp();
            if (_tokens.AccessToken is null)
            {
                State = PaymentScreenState.Unknown;
                FailWith("payment.sign_in");
                return;
            }

            var appointment = await _appointments.GetAsync(appointmentId);
            var payments = appointment.IsSuccess ? await _payments.ListMineAsync(appointmentId) : null;
            if (appointmentId != _appointmentId)
            {
                return;
            }

            var problem = appointment.Problem ?? payments?.Problem;
            if (problem is not null)
            {
                if (problem.IsConnectivity())
                {
                    // L'état affiché reste celui de la dernière lecture, signalé comme non à jour.
                    IsOffline = true;
                    FailWith(OfflineKey);
                }
                else
                {
                    Fail(problem);
                }

                return;
            }

            if (IsOffline)
            {
                IsOffline = false;
                ClearMessages();
            }

            Apply(appointment.Value!, payments!.Value!.Items.OrderByDescending(p => p.CreatedAt).ToList());
        }
        finally
        {
            _reading = false;
        }
    }

    private void Apply(AppointmentModel appointment, List<PaymentModel> payments)
    {
        Appointment = appointment;
        var latest = payments.FirstOrDefault();
        var open = payments.FirstOrDefault(p => p.IsOpen);
        var received = payments.FirstOrDefault(p => p.Status == PaymentStatuses.Succeeded);
        Payment = open ?? received ?? latest;
        _redirectUrl = open?.RedirectUrl;
        UpdateRemaining();
        if (appointment.HoldRemainingSeconds is not { } seconds || RemainingSeconds is not { } shown || Math.Abs(seconds - shown) > ToleratedDrift)
        {
            _holdSeconds = appointment.HoldRemainingSeconds;
            _readAt = _clock.GetTimestamp();
            UpdateRemaining();
        }

        State = appointment.Status switch
        {
            AppointmentStatuses.Confirmed => PaymentScreenState.Confirmed,
            AppointmentStatuses.Expired when open is null && received is not null => PaymentScreenState.LatePaid,
            AppointmentStatuses.Expired => PaymentScreenState.Expired,
            AppointmentStatuses.PendingPayment when open is not null => PaymentScreenState.Waiting,
            AppointmentStatuses.PendingPayment when received is not null => PaymentScreenState.Received,
            AppointmentStatuses.PendingPayment => PaymentScreenState.Ready,
            _ => PaymentScreenState.Closed,
        };
        FailureKey = State == PaymentScreenState.Ready && latest?.Status == PaymentStatuses.Failed
            ? $"payment.failure.{latest.FailureReason ?? "provider_error"}"
            : string.Empty;
        OnPropertyChanged(nameof(CanOpenPaymentPage));
    }

    private void UpdateRemaining() =>
        RemainingSeconds = _holdSeconds is { } seconds
            ? Math.Max(0, seconds - (int)_clock.GetElapsedTime(_readAt).TotalSeconds)
            : null;

    /// <summary>Numéro E.164, comme le contrôle du serveur.</summary>
    [GeneratedRegex(@"^\+[1-9]\d{7,14}\z")]
    private static partial Regex Msisdn();

    private sealed record Attempt(string Channel, string? Phone, Guid Key);
}
