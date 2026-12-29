using System.Collections;
using CommunityToolkit.Mvvm.ComponentModel;
using Healthy.Mobile.Core.Appointments;
using Healthy.Mobile.Core.Authentication;
using Healthy.Mobile.Core.Directory;
using Healthy.Mobile.Core.Patients;

namespace Healthy.Mobile.Core.ViewModels;

/// <summary>Rendez-vous d'une personne, à venir ou passés ; énumérable pour la liste groupée, égal à un groupe de même contenu (ANO-17-011).</summary>
public sealed record AppointmentGroup(string SectionKey, string PersonName, IReadOnlyList<AppointmentCardModel> Cards) : IEnumerable<AppointmentCardModel>
{
    /// <summary>Même section, même personne et mêmes rendez-vous.</summary>
    public bool Equals(AppointmentGroup? other) =>
        other is not null && SectionKey == other.SectionKey && PersonName == other.PersonName && Cards.SequenceEqual(other.Cards);

    /// <inheritdoc />
    public override int GetHashCode() => HashCode.Combine(SectionKey, PersonName, Cards.Count);

    /// <inheritdoc />
    public IEnumerator<AppointmentCardModel> GetEnumerator() => Cards.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

/// <summary>
/// Mes rendez-vous (US-034) : à venir puis passés, groupés par personne. Sans connexion, les rendez-vous à venir du cache local, datés. Le cache ne
/// garde ni acte ni motif, appartient au compte et est vidé avec la session.
/// </summary>
public sealed partial class MyAppointmentsViewModel : PatientScreenViewModel
{
    private const string Upcoming = "appointments.upcoming";
    private const string Past = "appointments.past";

    private readonly IAppointmentApi _api;
    private readonly IPatientAccountApi _patients;
    private readonly SessionService _session;
    private readonly IAppointmentCache _cache;
    private readonly TimeProvider _clock;
    private int _generation;

    [ObservableProperty] private bool _isSignedOut;
    [ObservableProperty] private bool _isFirstLoad;
    [ObservableProperty] private bool _isOffline;
    [ObservableProperty] private bool _isFromCache;
    [ObservableProperty] private bool _isEmpty;
    [ObservableProperty] private bool _isOfflineWithoutCopy;
    [ObservableProperty] private DateTimeOffset? _cachedAt;

    /// <summary>Crée l'écran.</summary>
    public MyAppointmentsViewModel(IAppointmentApi api, IPatientAccountApi patients, SessionService session, IAppointmentCache cache, TimeProvider? clock = null)
    {
        _api = api;
        _patients = patients;
        _session = session;
        _cache = cache;
        _clock = clock ?? TimeProvider.System;
    }

    /// <summary>Groupes à afficher, dans l'ordre.</summary>
    public ItemList<AppointmentGroup> Groups { get; } = [];

    /// <summary>(Re)charge la liste ; seul le dernier chargement demandé est affiché.</summary>
    public async Task LoadAsync()
    {
        var generation = ++_generation;
        ClearMessages();
        IsBusy = true;
        // L'indicateur ne s'affiche que sur un écran vide : au-dessus d'une liste déjà affichée, il la décalerait à chaque retour (ANO-17-011).
        IsFirstLoad = Groups.Count == 0;

        if (_session.AccessToken is null && _session.IsDeviceUnlocked)
        {
            await _session.RefreshAccessTokenAsync(null);
        }

        var token = _session.AccessToken;
        if (token is null && !_session.IsDeviceUnlocked)
        {
            Show(generation, [], signedOut: true);
            return;
        }

        var owner = token is null ? null : JwtClaims.Claim(token, "sub")?.GetString();
        if (token is null)
        {
            await ShowCacheAsync(generation, owner);
            return;
        }

        var upcoming = await _api.ListMineAsync(true);
        if (!upcoming.IsSuccess)
        {
            if (upcoming.Problem!.IsConnectivity())
            {
                await ShowCacheAsync(generation, owner);
            }
            else
            {
                Show(generation, [], problem: upcoming.Problem);
            }

            return;
        }

        var past = await _api.ListMineAsync(false);
        var persons = await PersonChoices.LoadAsync(_patients);
        if (generation != _generation)
        {
            return;
        }

        IReadOnlyList<PersonChoice> names = persons.IsSuccess ? persons.Value! : [];
        var next = Cards(upcoming.Value!.Items.OrderBy(a => a.Start), names);
        var groups = Grouped(Upcoming, next);
        if (past.IsSuccess)
        {
            groups.AddRange(Grouped(Past, Cards(past.Value!.Items.OrderByDescending(a => a.Start), names)));
        }

        // Déconnexion ou autre compte pendant la lecture : rien n'est copié sur l'appareil.
        if (_session.AccessToken is not null && _session.CacheOwner() == owner)
        {
            // Une attente de paiement n'est pas mémorisée : hors connexion, elle serait présentée comme encore vraie.
            await _cache.SaveAsync(new CachedAppointments(owner, _clock.GetUtcNow(), next
                .Where(c => c.Appointment.Status != AppointmentStatuses.PendingPayment)
                .Select(c => new CachedAppointment(c.Appointment.Id, c.Appointment.Code, c.Appointment.ProfessionalName, c.Appointment.SiteName,
                    c.Appointment.Start, c.Appointment.End, c.Appointment.Status, c.Appointment.PatientId, c.PersonName))
                .ToList()));
        }

        Show(generation, groups, problem: past.IsSuccess ? null : past.Problem);
    }

    private static List<AppointmentCardModel> Cards(IEnumerable<AppointmentModel> items, IReadOnlyList<PersonChoice> persons) =>
        items.Select(a => new AppointmentCardModel(a, persons.NameOf(a.PatientId))).ToList();

    private static List<AppointmentGroup> Grouped(string section, IReadOnlyList<AppointmentCardModel> cards) =>
        cards.GroupBy(c => c.PersonName).Select(g => new AppointmentGroup(section, g.Key, g.ToList())).ToList();

    private async Task ShowCacheAsync(int generation, string? owner)
    {
        if (generation != _generation)
        {
            return;
        }

        var now = _clock.GetUtcNow();
        var cached = await _cache.LoadAsync(owner);
        if (generation != _generation)
        {
            return;
        }

        var cards = (cached?.Items ?? []).Where(i => i.End > now).OrderBy(i => i.Start).Select(AppointmentCardModel.FromCache).ToList();
        Show(generation, Grouped(Upcoming, cards), offline: true, cachedAt: cached?.SavedAt);
    }

    private void Show(int generation, IReadOnlyList<AppointmentGroup> groups, bool signedOut = false, bool offline = false,
        DateTimeOffset? cachedAt = null, Api.ApiProblem? problem = null)
    {
        if (generation != _generation)
        {
            return;
        }

        Groups.ReplaceWith(groups);

        IsSignedOut = signedOut;
        IsOffline = offline;
        CachedAt = cachedAt;
        IsFromCache = cachedAt is not null;
        // Sans copie datée, l'application ne sait rien des rendez-vous : elle ne dit pas qu'il n'y en a aucun.
        IsOfflineWithoutCopy = offline && cachedAt is null;
        if (problem is not null)
        {
            Fail(problem);
        }

        IsEmpty = Groups.Count == 0 && !signedOut && problem is null && !IsOfflineWithoutCopy;
        IsFirstLoad = false;
        IsBusy = false;
    }
}
