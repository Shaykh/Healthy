using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Healthy.Mobile.Core.Appointments;
using Healthy.Mobile.Core.Authentication;
using Healthy.Mobile.Core.Directory;
using Healthy.Mobile.Core.Patients;

namespace Healthy.Mobile.Core.ViewModels;

/// <summary>Ce que le patient a choisi avant le récapitulatif : le créneau, une éventuelle offre de la liste d'attente et la personne invitée.</summary>
public sealed record BookingRequest(SlotSelectionModel Slot, Guid? OfferId = null, Guid? PreferredPatientId = null);

/// <summary>
/// Récapitulatif et confirmation d'un rendez-vous (US-031, US-032) : rien n'est confirmé sans la réponse du serveur. La clé d'idempotence est celle de
/// l'intention (créneau, personne, offre) : une nouvelle tentative après une coupure ne crée pas de doublon. Le choix reste en place le temps de se
/// connecter.
/// </summary>
public sealed partial class BookingViewModel : BookingRefusalViewModel
{
    private const string OfflineKey = "booking.offline";

    private readonly IAppointmentApi _api;
    private readonly IDirectoryApi _directory;
    private readonly IPatientAccountApi _patients;
    private readonly IAccessTokenSource _tokens;
    private readonly IdempotencyKeys _keys;
    private readonly IAppointmentCache _cache;
    private readonly TimeProvider _clock;
    private BookingRequest? _source;
    private BookingRequest? _current;
    private IReadOnlyList<SiteModel> _sites = [];

    [ObservableProperty] private bool _hasConditions;
    [ObservableProperty] private string _actLabel = string.Empty;
    [ObservableProperty] private int? _durationMinutes;
    [ObservableProperty] private int? _feeXof;
    [ObservableProperty] private int? _freeCancellationHours;
    [ObservableProperty] private string _professionalName = string.Empty;
    [ObservableProperty] private string _siteName = string.Empty;
    [ObservableProperty] private string _siteAddress = string.Empty;
    [ObservableProperty] private DateTimeOffset _when;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanConfirm))]
    private bool _isSignedIn;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanConfirm))]
    private PersonChoice? _selectedPerson;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanConfirm))]
    private bool _isSlotTaken;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanConfirm))]
    [NotifyPropertyChangedFor(nameof(IsConfirmed))]
    private AppointmentModel? _confirmed;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanConfirm))]
    [NotifyPropertyChangedFor(nameof(IsPendingPayment))]
    private AppointmentModel? _pendingPayment;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanConfirm))]
    [NotifyPropertyChangedFor(nameof(IsOnline))]
    private string? _paymentMode;
    [ObservableProperty] private bool _onSiteAllowed;
    [ObservableProperty] private bool _onlineAllowed;
    [ObservableProperty] private int? _onlineAmountXof;
    [ObservableProperty] private string? _onlineAmountKind;
    [ObservableProperty] private bool _depositRetainedWhenLate;

    /// <summary>Crée l'écran ; les clés d'idempotence sont partagées par toute l'application.</summary>
    public BookingViewModel(IAppointmentApi api, IDirectoryApi directory, IPatientAccountApi patients, IAccessTokenSource tokens, IdempotencyKeys keys,
        IAppointmentCache cache, TimeProvider? clock = null)
    {
        _api = api;
        _directory = directory;
        _patients = patients;
        _tokens = tokens;
        _keys = keys;
        _cache = cache;
        _clock = clock ?? TimeProvider.System;
        PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(IsBusy))
            {
                OnPropertyChanged(nameof(CanConfirm));
            }
        };
    }

    /// <summary>Titulaire et proches (vide tant que le patient n'est pas connecté).</summary>
    public ObservableCollection<PersonChoice> Persons { get; } = [];

    /// <summary>Créneaux proposés quand le créneau choisi vient d'être pris.</summary>
    public ObservableCollection<SlotDayModel> AlternativeDays { get; } = [];

    /// <summary>Vrai si le serveur a confirmé le rendez-vous.</summary>
    public bool IsConfirmed => Confirmed is not null;

    /// <summary>Vrai si le créneau est retenu et le paiement en ligne attendu.</summary>
    public bool IsPendingPayment => PendingPayment is not null;

    /// <summary>Vrai si le paiement en ligne est choisi.</summary>
    public bool IsOnline => PaymentMode == PaymentModes.Online;

    /// <summary>Vrai si la confirmation peut être demandée.</summary>
    public bool CanConfirm => HasConditions && IsSignedIn && SelectedPerson is not null && !IsSlotTaken && !IsConfirmed
        && !IsPendingPayment && !IsBusy;

    /// <summary>Choisit le mode de paiement, parmi ceux que le serveur propose.</summary>
    public void SelectPaymentMode(string mode)
    {
        if (mode == PaymentModes.Online ? OnlineAllowed : OnSiteAllowed)
        {
            PaymentMode = mode;
            ClearMessages();
        }
    }

    /// <summary>Affiche le récapitulatif ; revenir avec la même demande (après la connexion) garde le choix en cours.</summary>
    public async Task LoadAsync(BookingRequest request)
    {
        if (_source != request)
        {
            _source = _current = request;
            Confirmed = null;
            PendingPayment = null;
            PaymentMode = null;
            IsSlotTaken = false;
            HasConditions = false;
            Persons.Clear();
            AlternativeDays.Clear();
            SelectedPerson = null;
        }

        var current = _current!;
        ClearMessages();
        When = current.Slot.Start;
        IsSignedIn = _tokens.AccessToken is not null;
        IsBusy = true;
        try
        {
            if (!HasConditions && !await LoadConditionsAsync(current.Slot))
            {
                return;
            }

            if (IsSignedIn && Persons.Count == 0)
            {
                await LoadPersonsAsync(current.PreferredPatientId);
            }
        }
        finally
        {
            IsBusy = false;
            OnPropertyChanged(nameof(CanConfirm));
        }
    }

    /// <summary>Choisit la personne du rendez-vous.</summary>
    public void SelectPerson(PersonChoice person)
    {
        SelectedPerson = person;
        ClearMessages();
    }

    /// <summary>Remplace le créneau pris par un autre : c'est une nouvelle demande, sans l'offre de la liste d'attente.</summary>
    public void ChooseAlternative(SlotModel slot)
    {
        var current = _current!;
        _current = current with { OfferId = null, Slot = current.Slot with { SlotId = slot.Id, SiteId = slot.SiteId, Start = slot.Start } };
        When = slot.Start;
        ShowSite(slot.SiteId);
        IsSlotTaken = false;
        AlternativeDays.Clear();
        ClearMessages();
    }

    /// <summary>Confirme auprès du serveur ; hors connexion, rien n'est annoncé comme réservé.</summary>
    public async Task ConfirmAsync()
    {
        if (!CanConfirm)
        {
            return;
        }

        // Deux modes proposés et aucun choisi : on le demande, sans rien envoyer.
        if (PaymentMode is null)
        {
            FailWith("appointment.choose_payment_mode");
            return;
        }

        var current = _current!;
        var person = SelectedPerson!;
        var draft = new BookingDraft(current.Slot, person.BookingPatientId, current.OfferId, PaymentMode);
        var owner = _tokens.CacheOwner();
        ClearMessages();
        IsBusy = true;
        try
        {
            var outcome = await _api.BookAsync(draft, _keys.For(draft));
            var problem = outcome.Result.Problem;
            _keys.Settle(draft, problem);
            if (problem is null)
            {
                var confirmed = outcome.Result.Value!;
                await _cache.ApplyAsync(owner, _tokens, confirmed.Id, confirmed, person.Name, _clock.GetUtcNow());
                if (confirmed.Status == AppointmentStatuses.PendingPayment)
                {
                    // Créneau retenu : rien n'est confirmé avant la vérification du paiement par le serveur.
                    PendingPayment = confirmed;
                }
                else
                {
                    Confirmed = confirmed;
                }
            }
            else if (problem.IsConnectivity())
            {
                FailWith(OfflineKey);
            }
            else if (!Refuse(problem, person))
            {
                Fail(problem);
                if (problem.Code == "appointment.slot_unavailable")
                {
                    IsSlotTaken = true;
                    foreach (var day in SlotDayModel.Group(outcome.Alternatives))
                    {
                        AlternativeDays.Add(day);
                    }
                }
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task<bool> LoadConditionsAsync(SlotSelectionModel slot)
    {
        var conditions = await _api.GetConditionsAsync(slot.ProfessionalId, slot.SiteId, slot.ActId);
        if (!conditions.IsSuccess)
        {
            if (conditions.Problem!.IsConnectivity())
            {
                FailWith(OfflineKey);
            }
            else
            {
                Fail(conditions.Problem!);
            }

            return false;
        }

        var value = conditions.Value!;
        ActLabel = value.ActLabel;
        DurationMinutes = value.DurationMinutes;
        FeeXof = value.FeeXof;
        FreeCancellationHours = value.FreeCancellationHours;
        OnSiteAllowed = value.OnSiteAllowed;
        OnlineAllowed = value.OnlineAllowed;
        OnlineAmountXof = value.OnlineAmountXof;
        OnlineAmountKind = value.OnlineAmountKind;
        DepositRetainedWhenLate = value.DepositRetainedWhenLate;
        // Un seul mode proposé : il est retenu ; deux : le patient choisit.
        PaymentMode = value.OnlineAllowed
            ? value.OnSiteAllowed ? null : PaymentModes.Online
            : PaymentModes.OnSite;
        HasConditions = true;

        var profile = await _directory.GetProfessionalAsync(slot.ProfessionalId);
        if (profile.IsSuccess)
        {
            ProfessionalName = profile.Value!.DisplayName;
            _sites = profile.Value.Sites;
        }
        else
        {
            ProfessionalName = string.Empty;
            _sites = [];
            Fail(profile.Problem!);
        }

        ShowSite(slot.SiteId);
        return true;
    }

    private void ShowSite(Guid siteId)
    {
        var site = _sites.FirstOrDefault(s => s.Id == siteId);
        SiteName = site?.Name ?? string.Empty;
        SiteAddress = string.Join(", ", new[] { site?.AddressLine, site?.Neighbourhood, site?.Commune }.Where(p => !string.IsNullOrWhiteSpace(p)));
    }

    private async Task LoadPersonsAsync(Guid? preferred)
    {
        var persons = await PersonChoices.LoadAsync(_patients);
        if (!persons.IsSuccess)
        {
            Fail(persons.Problem!);
            return;
        }

        foreach (var person in persons.Value!)
        {
            Persons.Add(person);
        }

        SelectedPerson = Persons.FirstOrDefault(p => p.RealId == preferred) ?? Persons[0];
    }
}
