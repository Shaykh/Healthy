using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Healthy.Mobile.Core.Agenda;
using Healthy.Mobile.Core.Api;
using Healthy.Mobile.Core.Appointments;
using Healthy.Mobile.Core.Directory;
using Healthy.Mobile.Core.Establishments;

namespace Healthy.Mobile.Core.ViewModels;

/// <summary>
/// Agenda de Seneya Pro, <b>en lecture seule</b> (US-041, D12) : vues jour et semaine de l'établissement actif ; le praticien et le remplaçant ne voient que
/// leur agenda, le secrétariat, l'accueil et l'administration choisissent le praticien (route <c>getAgendaResources</c>) ; hors connexion, le dernier agenda
/// lu est montré avec sa date (« Données du &lt;date&gt; »).
/// </summary>
public sealed partial class AgendaViewModel : PatientScreenViewModel
{
    private const int NextAppointmentWindowDays = 42;

    private readonly IAgendaApi _api;
    private readonly IActiveEstablishment _establishment;
    private readonly IAgendaCache _cache;
    private readonly TimeProvider _clock;

    [ObservableProperty] private AgendaView _view = AgendaView.Day;
    [ObservableProperty] private DateOnly _date;
    [ObservableProperty] private Guid? _selectedPractitionerId;
    [ObservableProperty] private bool _isLoading;
    [ObservableProperty] private bool _isOffline;
    [ObservableProperty] private bool _isFromCache;
    [ObservableProperty] private DateTimeOffset? _cachedAt;
    [ObservableProperty] private bool _isEmpty;
    [ObservableProperty] private bool _needsPractitionerChoice;
    [ObservableProperty] private bool _canChoosePractitioner;
    [ObservableProperty] private string _professionalName = string.Empty;

    /// <summary>Crée l'écran ; l'horloge est injectée pour fixer « aujourd'hui ».</summary>
    public AgendaViewModel(IAgendaApi api, IActiveEstablishment establishment, IAgendaCache cache, TimeProvider? clock = null)
    {
        _api = api;
        _establishment = establishment;
        _cache = cache;
        _clock = clock ?? TimeProvider.System;
        _date = AbidjanTime.DateOf(_clock.GetUtcNow());
    }

    /// <summary>Jours de la vue courante, avec leurs lignes triées.</summary>
    public ObservableCollection<AgendaDayModel> Days { get; } = [];

    /// <summary>Praticiens que le secrétariat peut choisir (vide pour un praticien).</summary>
    public ObservableCollection<AgendaPractitionerModel> Practitioners { get; } = [];

    /// <summary>Premier chargement : liste des praticiens pour le secrétariat, puis agenda.</summary>
    public async Task InitializeAsync()
    {
        ClearMessages();
        CanChoosePractitioner = _establishment.CanChoosePractitioner;
        Practitioners.Clear();
        ProfessionalName = string.Empty;
        ApiProblem? directoryProblem = null;
        if (_establishment.CurrentId is not null)
        {
            // Praticien : sa propre ressource (nom affiché) ; secrétariat : tous les praticiens actifs de l'établissement.
            var own = CanChoosePractitioner ? null : _establishment.ProfessionalId;
            var resources = await _api.ListPractitionersAsync(own);
            if (resources.IsSuccess)
            {
                foreach (var practitioner in resources.Value!)
                {
                    if (CanChoosePractitioner)
                    {
                        Practitioners.Add(practitioner);
                    }
                    else if (practitioner.Id == own)
                    {
                        ProfessionalName = practitioner.DisplayName;
                    }
                }
            }
            else if (!resources.Problem!.IsConnectivity() && CanChoosePractitioner)
            {
                directoryProblem = resources.Problem;
            }
        }

        await RefreshAsync();
        if (directoryProblem is not null)
        {
            Fail(directoryProblem);
        }
    }

    /// <summary>Change de vue (jour ou semaine) et relit l'agenda.</summary>
    public Task SetViewAsync(AgendaView view)
    {
        View = view;
        return RefreshAsync();
    }

    /// <summary>Avance (<paramref name="steps"/> positif) ou recule d'une période de la vue courante (un jour ou une semaine).</summary>
    public Task ShiftAsync(int steps)
    {
        Date = Date.AddDays(steps * (View == AgendaView.Week ? 7 : 1));
        return RefreshAsync();
    }

    /// <summary>Retourne à aujourd'hui.</summary>
    public Task GoToTodayAsync()
    {
        Date = AbidjanTime.DateOf(_clock.GetUtcNow());
        return RefreshAsync();
    }

    /// <summary>Nombre de fenêtres de 42 jours lues au plus : elles couvrent l'horizon maximal de réservation (180 jours).</summary>
    public const int NextAppointmentWindows = 5;

    /// <summary>
    /// Ouvre le jour du prochain rendez-vous à venir (confirmé ou en attente de paiement…), en lisant l'agenda par fenêtres successives ; sans
    /// rendez-vous, la période affichée est gardée.
    /// </summary>
    public async Task GoToNextAppointmentAsync()
    {
        ClearMessages();
        var professionalId = _establishment.CurrentId is null ? null
            : _establishment.CanChoosePractitioner ? SelectedPractitionerId : _establishment.ProfessionalId;
        if (professionalId is not { } target)
        {
            await RefreshAsync();
            return;
        }

        var now = _clock.GetUtcNow();
        var from = AbidjanTime.StartOf(AbidjanTime.DateOf(now));
        IsLoading = true;
        try
        {
            for (var window = 0; window < NextAppointmentWindows; window++, from = from.AddDays(NextAppointmentWindowDays))
            {
                var result = await _api.GetAgendaAsync(target, from, from.AddDays(NextAppointmentWindowDays));
                if (!result.IsSuccess)
                {
                    if (result.Problem!.IsConnectivity())
                    {
                        FailWith("agenda.next_offline");
                    }
                    else
                    {
                        Fail(result.Problem!);
                    }

                    return;
                }

                var next = (result.Value ?? [])
                    .Where(i => i.Kind == AgendaItemKind.Appointment && i.End > now && i.Status is not ("cancelled" or "expired" or "completed" or "no_show"))
                    .MinBy(i => i.Start);
                if (next is not null)
                {
                    Date = AbidjanTime.DateOf(next.Start);
                    View = AgendaView.Day;
                    await RefreshAsync();
                    return;
                }
            }

            Succeed("agenda.no_next_appointment");
        }
        finally
        {
            IsLoading = false;
        }
    }

    /// <summary>Choisit le praticien dont le secrétariat lit l'agenda.</summary>
    public Task SelectPractitionerAsync(Guid professionalId)
    {
        SelectedPractitionerId = professionalId;
        ProfessionalName = Practitioners.FirstOrDefault(p => p.Id == professionalId)?.DisplayName ?? string.Empty;
        return RefreshAsync();
    }

    /// <summary>Relit l'agenda de la fenêtre courante ; sans connexion, le dernier agenda lu est montré avec sa date.</summary>
    public async Task RefreshAsync()
    {
        ClearMessages();
        CanChoosePractitioner = _establishment.CanChoosePractitioner;
        IsOffline = false;
        IsFromCache = false;
        CachedAt = null;
        Days.Clear();
        IsEmpty = true;

        if (_establishment.CurrentId is not { } establishmentId)
        {
            NeedsPractitionerChoice = false;
            FailWith("agenda.choose_establishment");
            return;
        }

        var professionalId = CanChoosePractitioner ? SelectedPractitionerId : _establishment.ProfessionalId;
        NeedsPractitionerChoice = CanChoosePractitioner && professionalId is null;
        if (NeedsPractitionerChoice)
        {
            return;
        }

        if (professionalId is not { } target)
        {
            FailWith("agenda.no_professional");
            return;
        }

        var (from, to) = Window();
        IsLoading = true;
        // Relevé avant l'appel : une réponse arrivée après la déconnexion ne recrée pas la copie.
        var generation = _cache.Generation;
        try
        {
            var result = await _api.GetAgendaAsync(target, from, to);
            if (result.IsSuccess)
            {
                var items = result.Value ?? [];
                // Ni le motif d'un blocage (texte libre) ni l'acte d'un rendez-vous (qui peut révéler une spécialité) ne sont mémorisés (REV-15-007).
                var storable = items.Select(i => i with { Label = null }).ToList();
                _cache.Save(establishmentId, new CachedAgenda(new AgendaSnapshot(establishmentId, target, from, to, storable), _clock.GetUtcNow()), generation);
                Fill(items, from);
                return;
            }

            if (!result.Problem!.IsConnectivity())
            {
                Fail(result.Problem!);
                return;
            }

            IsOffline = true;
            if (_cache.Load(establishmentId) is { } cached
                && cached.Snapshot.ProfessionalId == target
                && cached.Snapshot.From <= from
                && cached.Snapshot.To >= to)
            {
                IsFromCache = true;
                CachedAt = cached.SavedAt;
                Fill(cached.Snapshot.Items, from);
            }
        }
        finally
        {
            IsLoading = false;
        }
    }

    private (DateTimeOffset From, DateTimeOffset To) Window()
    {
        var first = View == AgendaView.Week ? Date.AddDays(-(((int)Date.DayOfWeek + 6) % 7)) : Date;
        var from = AbidjanTime.StartOf(first);
        return (from, from.AddDays(View == AgendaView.Week ? 7 : 1));
    }

    private void Fill(IReadOnlyList<AgendaItem> items, DateTimeOffset from)
    {
        var days = View == AgendaView.Week ? 7 : 1;
        var first = AbidjanTime.DateOf(from);
        for (var index = 0; index < days; index++)
        {
            var day = first.AddDays(index);
            var ofDay = items
                .Where(i => AbidjanTime.DateOf(i.Start) == day)
                .OrderBy(i => i.Start)
                .ThenBy(i => i.Kind)
                .ToList();
            Days.Add(new AgendaDayModel(day, ofDay));
        }

        IsEmpty = Days.All(d => d.Items.Count == 0);
    }
}
