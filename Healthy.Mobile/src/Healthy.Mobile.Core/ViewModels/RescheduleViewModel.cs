using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Healthy.Mobile.Core.Appointments;
using Healthy.Mobile.Core.Authentication;
using Healthy.Mobile.Core.Directory;
using Healthy.Mobile.Core.Patients;

namespace Healthy.Mobile.Core.ViewModels;

/// <summary>
/// Déplacement d'un rendez-vous (US-036, V3) : même praticien, même acte, sur les sites du même établissement. Le rendez-vous initial reste tant que le
/// serveur n'a pas confirmé le nouveau créneau.
/// </summary>
public sealed partial class RescheduleViewModel : BookingRefusalViewModel
{
    private const string OfflineKey = "appointments.offline_reschedule";

    private readonly IAppointmentApi _api;
    private readonly IDirectoryApi _directory;
    private readonly IPatientAccountApi _patients;
    private readonly IAccessTokenSource _tokens;
    private readonly IAppointmentCache _cache;
    private readonly IdempotencyKeys _keys;
    private readonly TimeProvider _clock;
    private AppointmentModel? _appointment;
    private HashSet<Guid> _sites = [];

    [ObservableProperty] private string _professionalName = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanConfirm))]
    private SlotModel? _chosenSlot;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanConfirm))]
    private bool _isSlotTaken;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanConfirm))]
    private bool _isDone;

    /// <summary>Crée l'écran ; les créneaux sont présentés par <paramref name="slots"/>.</summary>
    public RescheduleViewModel(
        IAppointmentApi api,
        IDirectoryApi directory,
        IPatientAccountApi patients,
        IAccessTokenSource tokens,
        IAppointmentCache cache,
        IdempotencyKeys keys,
        SlotPickerViewModel slots,
        TimeProvider? clock = null)
    {
        _api = api;
        _directory = directory;
        _patients = patients;
        _tokens = tokens;
        _cache = cache;
        _keys = keys;
        _clock = clock ?? TimeProvider.System;
        Slots = slots;
        PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(IsBusy))
            {
                OnPropertyChanged(nameof(CanConfirm));
            }
        };
    }

    /// <summary>Créneaux libres proposés.</summary>
    public SlotPickerViewModel Slots { get; }

    /// <summary>Créneaux proposés quand le créneau choisi vient d'être pris.</summary>
    public ObservableCollection<SlotDayModel> AlternativeDays { get; } = [];

    /// <summary>Vrai si le déplacement peut être demandé.</summary>
    public bool CanConfirm => ChosenSlot is not null && !IsSlotTaken && !IsDone && !IsBusy;

    /// <summary>Charge le rendez-vous puis les créneaux de son établissement.</summary>
    public async Task LoadAsync(Guid appointmentId)
    {
        ClearMessages();
        ChosenSlot = null;
        IsSlotTaken = false;
        IsDone = false;
        AlternativeDays.Clear();
        IsBusy = true;
        try
        {
            var appointment = await _api.GetAsync(appointmentId);
            if (!appointment.IsSuccess)
            {
                FailFor(appointment.Problem!);
                return;
            }

            var value = appointment.Value!;
            var profile = await _directory.GetProfessionalAsync(value.ProfessionalId!.Value);
            if (!profile.IsSuccess)
            {
                FailFor(profile.Problem!);
                return;
            }

            _appointment = value;
            ProfessionalName = profile.Value!.DisplayName;
            _sites = profile.Value.Sites.Where(s => s.EstablishmentId == value.EstablishmentId).Select(s => s.Id).ToHashSet();
            var act = new ActModel(value.ActId!.Value, value.ActLabel ?? string.Empty, (int)(value.End - value.Start).TotalMinutes, null, null, false, true);
            await Slots.InitializeAsync(value.ProfessionalId.Value, [act], siteIds: _sites);
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>Choisit le nouveau créneau.</summary>
    public void Choose(SlotModel slot)
    {
        ChosenSlot = slot;
        IsSlotTaken = false;
        AlternativeDays.Clear();
        ClearMessages();
    }

    /// <summary>Demande le déplacement au serveur.</summary>
    public async Task ConfirmAsync()
    {
        if (!CanConfirm || _appointment is not { } appointment)
        {
            return;
        }

        var slot = ChosenSlot!;
        var selection = new SlotSelectionModel(appointment.ProfessionalId!.Value, slot.SiteId, appointment.ActId!.Value, slot.Start, slot.Id);
        var intent = (appointment.Id, selection);
        var owner = _tokens.CacheOwner();
        ClearMessages();
        IsBusy = true;
        try
        {
            var outcome = await _api.RescheduleAsync(appointment.Id, selection, _keys.For(intent));
            var problem = outcome.Result.Problem;
            _keys.Settle(intent, problem);
            if (problem is null)
            {
                await CopyAsync(owner, appointment.Id, outcome.Result.Value!);
                IsDone = true;
                Succeed("appointments.rescheduled");
                return;
            }

            if (Refuse(problem))
            {
                return;
            }

            FailFor(problem);
            if (problem.Code == "appointment.slot_unavailable")
            {
                IsSlotTaken = true;
                foreach (var day in SlotDayModel.Group(outcome.Alternatives.Where(s => _sites.Contains(s.SiteId))))
                {
                    AlternativeDays.Add(day);
                }
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>Reporte le nouvel horaire dans la copie hors connexion ; le prénom n'est demandé que si le rendez-vous n'y était pas.</summary>
    private async Task CopyAsync(string? owner, Guid appointmentId, AppointmentModel moved)
    {
        var name = string.Empty;
        if ((await _cache.LoadAsync(owner))?.Items.Any(i => i.Id == appointmentId) != true)
        {
            var persons = await PersonChoices.LoadAsync(_patients);
            name = persons.IsSuccess ? persons.Value!.NameOf(moved.PatientId) : string.Empty;
        }

        await _cache.ApplyAsync(owner, _tokens, appointmentId, moved, name, _clock.GetUtcNow());
    }

    private void FailFor(Api.ApiProblem problem)
    {
        if (problem.IsConnectivity())
        {
            FailWith(OfflineKey);
        }
        else
        {
            Fail(problem);
        }
    }
}
