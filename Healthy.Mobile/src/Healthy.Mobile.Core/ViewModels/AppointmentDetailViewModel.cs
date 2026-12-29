using CommunityToolkit.Mvvm.ComponentModel;
using Healthy.Mobile.Core.Appointments;
using Healthy.Mobile.Core.Authentication;
using Healthy.Mobile.Core.Directory;
using Healthy.Mobile.Core.Patients;
using Healthy.Mobile.Core.Payments;

namespace Healthy.Mobile.Core.ViewModels;

/// <summary>
/// Détail d'un rendez-vous (US-035, US-038) : annulation en deux temps (avertissement si le délai gratuit est passé, motif facultatif jamais conservé
/// sur l'appareil, affiché dans le détail lu auprès du serveur),
/// calendrier et partage. Sans connexion, la copie locale ; annulation et déplacement sont refusés.
/// </summary>
public sealed partial class AppointmentDetailViewModel : PatientScreenViewModel
{
    private const string OfflineCancelKey = "appointments.offline_cancel";
    private const string OfflineRescheduleKey = "appointments.offline_reschedule";

    private readonly IAppointmentApi _api;
    private readonly IPatientAccountApi _patients;
    private readonly IAccessTokenSource _tokens;
    private readonly IAppointmentCache _cache;
    private readonly ICalendarPublisher _calendar;
    private readonly INativeActions _actions;
    private readonly DirectoryOptions _options;
    private readonly IPaymentApi _payments;
    // Paiement encaissé du rendez-vous confirmé ; absent tant qu'il n'a pas pu être lu.
    private PaymentModel? _collected;
    private readonly TimeProvider _clock;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanChange))]
    [NotifyPropertyChangedFor(nameof(CanCancel))]
    [NotifyPropertyChangedFor(nameof(CanPay))]
    [NotifyPropertyChangedFor(nameof(CancellationNoticeKey))]
    [NotifyPropertyChangedFor(nameof(CancellationNoticeAmount))]
    [NotifyPropertyChangedFor(nameof(IsLate))]
    [NotifyPropertyChangedFor(nameof(CanShare))]
    [NotifyPropertyChangedFor(nameof(CancellationReason))]
    private AppointmentCardModel? _card;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanShare))]
    [NotifyPropertyChangedFor(nameof(CanPay))]
    private bool _isOffline;
    [ObservableProperty] private DateTimeOffset? _cachedAt;
    [ObservableProperty] private bool _isConfirmingCancel;
    [ObservableProperty] private string _reason = string.Empty;

    /// <summary>Crée l'écran.</summary>
    public AppointmentDetailViewModel(
        IAppointmentApi api,
        IPatientAccountApi patients,
        IAccessTokenSource tokens,
        IAppointmentCache cache,
        ICalendarPublisher calendar,
        INativeActions actions,
        DirectoryOptions options,
        IPaymentApi payments,
        TimeProvider? clock = null)
    {
        _api = api;
        _patients = patients;
        _tokens = tokens;
        _cache = cache;
        _calendar = calendar;
        _actions = actions;
        _options = options;
        _payments = payments;
        _clock = clock ?? TimeProvider.System;
    }

    private string? Owner => _tokens.CacheOwner();

    /// <summary>Vrai si le rendez-vous est confirmé et à venir : il peut être déplacé.</summary>
    public bool CanChange => Card is { } card && card.Appointment.Status == AppointmentStatuses.Confirmed && card.Appointment.Start > _clock.GetUtcNow();

    /// <summary>Vrai si le rendez-vous peut être annulé : confirmé ou en attente de paiement, et à venir.</summary>
    public bool CanCancel => CanChange
        || (Card?.Appointment is { Status: AppointmentStatuses.PendingPayment } pending && pending.Start > _clock.GetUtcNow());

    /// <summary>Vrai si l'écran de paiement peut être ouvert (jamais hors connexion).</summary>
    public bool CanPay => !IsOffline && Card?.Appointment.Status == AppointmentStatuses.PendingPayment;

    /// <summary>Clé du sort de l'argent affiché avant la confirmation d'une annulation (RG-036).</summary>
    public string CancellationNoticeKey => Card?.Appointment switch
    {
        { Status: AppointmentStatuses.PendingPayment } => "appointments.cancel_pending",
        { PaymentMode: PaymentModes.Online, OnlineAmountXof: not null } paid => OnlineNoticeKey(!IsLate || paid.OnlineAmountKind == OnlineAmountKinds.FullFee),
        _ when IsLate => "appointments.late",
        _ => string.Empty,
    };

    /// <summary>Montant cité par le message d'annulation : ce qui reste à rembourser (ou à retenir) ; aucun quand le paiement n'est pas connu.</summary>
    public int? CancellationNoticeAmount => Card?.Appointment switch
    {
        { Status: AppointmentStatuses.Confirmed, PaymentMode: PaymentModes.Online } when _collected is null || Rest(_collected) == 0 => null,
        { Status: AppointmentStatuses.Confirmed, PaymentMode: PaymentModes.Online } when Rest(_collected!) < _collected!.AmountXof => Rest(_collected),
        var appointment => appointment?.OnlineAmountXof,
    };

    private static int Rest(PaymentModel payment) => Math.Max(0, payment.AmountXof - payment.ReservedRefundXof);

    private string OnlineNoticeKey(bool refundable)
    {
        var suffix = _collected switch
        {
            null => "_unknown",
            _ when Rest(_collected) == 0 => null,
            _ when Rest(_collected) < _collected.AmountXof => "_remaining",
            _ => string.Empty,
        };
        return suffix is null ? "appointments.cancel_nothing_left" : (refundable ? "appointments.cancel_refunded" : "appointments.cancel_retained") + suffix;
    }

    /// <summary>Vrai si le délai d'annulation gratuite est passé (avertissement seulement : le paiement se fait sur place).</summary>
    public bool IsLate => Card?.Appointment.CancellableFreeUntil is { } until && _clock.GetUtcNow() > until;

    /// <summary>Vrai si la fiche du praticien peut être partagée.</summary>
    public bool CanShare => !IsOffline && Card?.Appointment.ProfessionalId is not null;

    /// <summary>Motif d'annulation à afficher : rendez-vous annulé et motif renseigné, sinon <see langword="null"/>.</summary>
    public string? CancellationReason =>
        Card?.Appointment is { Status: AppointmentStatuses.Cancelled, CancellationReason: { Length: > 0 } reason } ? reason : null;

    /// <summary>Charge le rendez-vous.</summary>
    public async Task LoadAsync(Guid appointmentId)
    {
        ClearMessages();
        IsConfirmingCancel = false;
        Reason = string.Empty;
        IsOffline = false;
        CachedAt = null;
        _collected = null;
        IsBusy = true;
        try
        {
            var result = await _api.GetAsync(appointmentId);
            if (result.IsSuccess)
            {
                var persons = await PersonChoices.LoadAsync(_patients);
                var name = persons.IsSuccess ? persons.Value!.NameOf(result.Value!.PatientId) : string.Empty;
                _collected = await ReadCollectedAsync(result.Value!);
                Card = new AppointmentCardModel(result.Value!, name);
                return;
            }

            Card = null;
            if (result.Problem!.IsConnectivity()
                && await _cache.LoadAsync(Owner) is { } cached
                && cached.Items.FirstOrDefault(i => i.Id == appointmentId) is { } item)
            {
                IsOffline = true;
                CachedAt = cached.SavedAt;
                Card = AppointmentCardModel.FromCache(item);
                return;
            }

            Fail(result.Problem!);
        }
        finally
        {
            IsBusy = false;
        }
    }

    // Lecture au mieux : le serveur reste seul juge du montant remboursé.
    private async Task<PaymentModel?> ReadCollectedAsync(AppointmentModel appointment)
    {
        if (appointment is not { Status: AppointmentStatuses.Confirmed, PaymentMode: PaymentModes.Online })
        {
            return null;
        }

        var listing = await _payments.ListMineAsync(appointment.Id);
        return listing.IsSuccess
            ? listing.Value!.Items.FirstOrDefault(p => p.Status is PaymentStatuses.Succeeded or PaymentStatuses.Refunded)
            : null;
    }

    /// <summary>Premier temps de l'annulation : affiche la demande de confirmation.</summary>
    public void AskCancel()
    {
        ClearMessages();
        if (IsOffline)
        {
            FailWith(OfflineCancelKey);
            return;
        }

        IsConfirmingCancel = CanCancel;
    }

    /// <summary>Renonce à l'annulation.</summary>
    public void Abandon()
    {
        IsConfirmingCancel = false;
        Reason = string.Empty;
    }

    /// <summary>Annule auprès du serveur.</summary>
    public async Task ConfirmCancelAsync()
    {
        if (!IsConfirmingCancel || IsBusy || Card is not { } card)
        {
            return;
        }

        ClearMessages();
        IsBusy = true;
        try
        {
            var owner = Owner;
            var result = await _api.CancelAsync(card.Appointment.Id, Reason);
            if (!result.IsSuccess)
            {
                if (result.Problem!.IsConnectivity())
                {
                    FailWith(OfflineCancelKey);
                }
                else
                {
                    Fail(result.Problem!);
                }

                return;
            }

            Card = card with { Appointment = result.Value! };
            await _cache.ApplyAsync(owner, _tokens, card.Appointment.Id, result.Value!, card.PersonName, _clock.GetUtcNow());

            var withReason = !string.IsNullOrWhiteSpace(Reason);
            Abandon();
            Succeed("appointments.cancelled");

            // La réponse d'une annulation ne porte pas le motif : seul le détail le rend. Lecture au mieux, l'annulation est acquise.
            if (withReason && await _api.GetAsync(card.Appointment.Id) is { IsSuccess: true } detail)
            {
                Card = card with { Appointment = result.Value! with { CancellationReason = detail.Value!.CancellationReason } };
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>Vrai si l'écran de déplacement peut être ouvert.</summary>
    public bool AskReschedule()
    {
        ClearMessages();
        if (IsOffline)
        {
            FailWith(OfflineRescheduleKey);
            return false;
        }

        return CanChange;
    }

    /// <summary>Remet à l'appareil le fichier de calendrier : ni acte, ni motif.</summary>
    public async Task AddToCalendarAsync(string title)
    {
        if (Card?.Appointment is not { } appointment)
        {
            return;
        }

        var content = ICalendarFile.Build(appointment.Id, title, appointment.ProfessionalName, appointment.SiteName, appointment.Start, appointment.End, _clock.GetUtcNow());
        await _calendar.PublishAsync(ICalendarFile.FileName, content);
    }

    /// <summary>Partage la fiche publique du praticien (jamais le rendez-vous).</summary>
    public async Task ShareAsync()
    {
        if (CanShare && Card!.Appointment is { } appointment)
        {
            await _actions.ShareAsync(appointment.ProfessionalName, ShareLinks.Professional(_options.PatientWebBaseUrl, appointment.ProfessionalId!.Value));
        }
    }
}
