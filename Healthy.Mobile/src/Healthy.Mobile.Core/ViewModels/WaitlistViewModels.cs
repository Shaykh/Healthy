using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Healthy.Mobile.Core.Appointments;
using Healthy.Mobile.Core.Authentication;
using Healthy.Mobile.Core.Patients;

namespace Healthy.Mobile.Core.ViewModels;

/// <summary>Une inscription et la personne concernée.</summary>
public sealed record WaitlistItem(WaitlistEntryModel Entry, string PersonName);

/// <summary>Mes inscriptions sur liste d'attente (US-037).</summary>
public sealed partial class WaitlistViewModel : PatientScreenViewModel
{
    private readonly IAppointmentApi _api;
    private readonly IPatientAccountApi _patients;
    private readonly IAccessTokenSource _tokens;

    [ObservableProperty] private bool _isSignedOut;
    [ObservableProperty] private bool _isEmpty;

    /// <summary>Crée l'écran.</summary>
    public WaitlistViewModel(IAppointmentApi api, IPatientAccountApi patients, IAccessTokenSource tokens)
    {
        _api = api;
        _patients = patients;
        _tokens = tokens;
    }

    /// <summary>Inscriptions.</summary>
    public ObservableCollection<WaitlistItem> Items { get; } = [];

    /// <summary>(Re)charge les inscriptions.</summary>
    public async Task LoadAsync()
    {
        ClearMessages();
        IsEmpty = false;
        IsSignedOut = _tokens.AccessToken is null;
        if (IsSignedOut)
        {
            Items.Clear();
            return;
        }

        IsBusy = true;
        try
        {
            var entries = await _api.ListWaitlistAsync();
            if (!entries.IsSuccess)
            {
                Items.Clear();
                Fail(entries.Problem!);
                return;
            }

            var persons = await PersonChoices.LoadAsync(_patients);
            IReadOnlyList<PersonChoice> names = persons.IsSuccess ? persons.Value! : [];
            Items.Clear();
            foreach (var entry in entries.Value!)
            {
                Items.Add(new WaitlistItem(entry, names.NameOf(entry.PatientId)));
            }

            IsEmpty = Items.Count == 0;
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>Se retire de la liste.</summary>
    public async Task RemoveAsync(WaitlistItem item)
    {
        ClearMessages();
        var result = await _api.LeaveWaitlistAsync(item.Entry.Id);
        if (!result.IsSuccess)
        {
            Fail(result.Problem!);

            // Déjà retirée ou honorée : elle n'existe plus, elle quitte l'écran.
            if (result.Problem!.Code != "appointment.waitlist_entry_not_found")
            {
                return;
            }
        }
        else
        {
            Succeed("waitlist.left");
        }

        Items.Remove(item);
        IsEmpty = Items.Count == 0;
    }
}

/// <summary>Inscription sur la liste d'attente d'un praticien (US-037), pour soi ou un proche, avec une date limite facultative.</summary>
public sealed partial class WaitlistJoinViewModel : BookingRefusalViewModel
{
    private readonly IAppointmentApi _api;
    private readonly IPatientAccountApi _patients;
    private readonly IAccessTokenSource _tokens;
    private readonly IdempotencyKeys _keys;
    private Guid _professionalId;

    [ObservableProperty] private string _professionalName = string.Empty;
    [ObservableProperty] private bool _isSignedOut;
    [ObservableProperty] private bool _hasDeadline;
    [ObservableProperty] private DateTime _deadline = DateTime.Today.AddDays(30);
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanJoin))]
    private PersonChoice? _selectedPerson;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanJoin))]
    private bool _isJoined;

    /// <summary>Crée l'écran.</summary>
    public WaitlistJoinViewModel(IAppointmentApi api, IPatientAccountApi patients, IAccessTokenSource tokens, IdempotencyKeys keys)
    {
        _api = api;
        _patients = patients;
        _tokens = tokens;
        _keys = keys;
    }

    /// <summary>Titulaire et proches.</summary>
    public ObservableCollection<PersonChoice> Persons { get; } = [];

    /// <summary>Vrai si l'inscription peut être demandée.</summary>
    public bool CanJoin => SelectedPerson is not null && !IsJoined;

    /// <summary>Prépare l'inscription.</summary>
    public async Task LoadAsync(Guid professionalId, string professionalName)
    {
        // Retour sur le même praticien (après avoir complété un profil ou un consentement) : la personne choisie est gardée.
        var previous = professionalId == _professionalId ? SelectedPerson?.RealId : null;
        ClearMessages();
        _professionalId = professionalId;
        ProfessionalName = professionalName;
        IsJoined = false;
        SelectedPerson = null;
        Persons.Clear();
        IsSignedOut = _tokens.AccessToken is null;
        if (IsSignedOut)
        {
            return;
        }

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

        SelectedPerson = Persons.FirstOrDefault(p => previous is not null && p.RealId == previous) ?? Persons[0];
    }

    /// <summary>Choisit la personne.</summary>
    public void SelectPerson(PersonChoice person)
    {
        SelectedPerson = person;
        ClearMessages();
    }

    /// <summary>S'inscrit.</summary>
    public async Task JoinAsync()
    {
        if (!CanJoin || IsBusy)
        {
            return;
        }

        DateTimeOffset? until = HasDeadline
            ? AbidjanTime.StartOf(DateOnly.FromDateTime(Deadline)).AddDays(1).AddSeconds(-1)
            : null;
        var intent = (_professionalId, SelectedPerson!.BookingPatientId, until);
        ClearMessages();
        IsBusy = true;
        try
        {
            var result = await _api.JoinWaitlistAsync(_professionalId, intent.BookingPatientId, until, _keys.For(intent));
            _keys.Settle(intent, result.Problem);
            if (!result.IsSuccess)
            {
                if (!Refuse(result.Problem!, SelectedPerson))
                {
                    Fail(result.Problem!);
                }

                return;
            }

            IsJoined = true;
            Succeed("waitlist.joined");
        }
        finally
        {
            IsBusy = false;
        }
    }
}

/// <summary>Offre d'un créneau libéré, ouverte depuis une notification (US-037) : la confirmer passe par le récapitulatif.</summary>
public sealed partial class WaitlistOfferViewModel : PatientScreenViewModel
{
    private readonly IAppointmentApi _api;
    private readonly IAccessTokenSource _tokens;

    [ObservableProperty] private WaitlistOfferModel? _offer;
    [ObservableProperty] private bool _isSignedOut;

    /// <summary>Crée l'écran.</summary>
    public WaitlistOfferViewModel(IAppointmentApi api, IAccessTokenSource tokens)
    {
        _api = api;
        _tokens = tokens;
    }

    /// <summary>Charge l'offre.</summary>
    public async Task LoadAsync(Guid offerId)
    {
        ClearMessages();
        Offer = null;
        IsSignedOut = _tokens.AccessToken is null;
        if (IsSignedOut)
        {
            return;
        }

        IsBusy = true;
        try
        {
            var result = await _api.GetOfferAsync(offerId);
            if (result.IsSuccess)
            {
                Offer = result.Value;
            }
            else
            {
                Fail(result.Problem!);
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>Demande de réservation de l'offre, ou <see langword="null"/> si elle n'est pas utilisable.</summary>
    public BookingRequest? ToBookingRequest() => Offer is { } offer ? new BookingRequest(offer.Slot, offer.Id, offer.PatientId) : null;
}
