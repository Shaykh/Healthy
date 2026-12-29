using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Healthy.Mobile.Core.Appointments;
using Healthy.Mobile.Core.Directory;

namespace Healthy.Mobile.Core.ViewModels;

/// <summary>Un jour de créneaux libres (heure d'Abidjan).</summary>
public sealed record SlotDayModel(DateOnly Date, IReadOnlyList<SlotModel> Slots)
{
    /// <summary>Jour lisible dans la langue de l'application (« mardi 22 décembre »).</summary>
    public string DayLabel => Date.ToString("dddd d MMMM", System.Globalization.CultureInfo.CurrentUICulture);

    /// <summary>Range des créneaux par jour d'Abidjan, dans l'ordre.</summary>
    public static IEnumerable<SlotDayModel> Group(IEnumerable<SlotModel> slots) =>
        slots.GroupBy(s => AbidjanTime.DateOf(s.Start)).OrderBy(g => g.Key).Select(g => new SlotDayModel(g.Key, g.OrderBy(s => s.Start).ToList()));

    /// <summary>Même jour et mêmes créneaux : une relecture identique ne redessine rien (ANO-17-011).</summary>
    public bool Equals(SlotDayModel? other) => other is not null && Date == other.Date && Slots.SequenceEqual(other.Slots);

    /// <inheritdoc />
    public override int GetHashCode() => HashCode.Combine(Date, Slots.Count);
}

/// <summary>
/// Créneaux de la fiche praticien (US-030, D10) : choix de l'acte, puis des jours et créneaux sur 7 jours (3 en mode « données réduites »).
/// Le choix d'un créneau ouvre le récapitulatif (US-031), qui seul réserve ; hors connexion, aucun créneau (jamais de cache,
/// un créneau périmé serait faux). La fenêtre se déplace par « Jours précédents » et « Jours suivants » (ANO-15-004), d'aujourd'hui à l'horizon
/// maximal d'un établissement ; le serveur applique ensuite l'horizon propre à l'établissement (RG-030).
/// </summary>
public sealed partial class SlotPickerViewModel : PatientScreenViewModel
{
    /// <summary>Nombre de jours affichés en usage normal.</summary>
    public const int DefaultDays = 7;

    /// <summary>Nombre de jours affichés en mode « données réduites ».</summary>
    public const int ReducedDays = 3;

    /// <summary>Horizon de réservation maximal d'un établissement (<c>EstablishmentSettings.bookingHorizonDays</c>).</summary>
    public const int MaxHorizonDays = 180;

    private readonly IAvailabilityApi _api;
    private readonly IDataSavingSettings _dataSaving;
    private readonly TimeProvider _clock;
    private Guid _professionalId;
    private Guid? _siteId;
    private IReadOnlyCollection<Guid>? _siteIds;
    private int _generation;

    [ObservableProperty] private ActModel? _selectedAct;
    [ObservableProperty] private SlotModel? _selectedSlot;
    [ObservableProperty] private bool _isLoading;
    [ObservableProperty] private bool _isOffline;
    [ObservableProperty] private bool _hasNoSlots;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WindowEnd))]
    private int _windowDays = DefaultDays;
    [ObservableProperty] private bool _hasActs;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WindowEnd))]
    private DateOnly _windowStart;
    [ObservableProperty] private bool _canGoBack;
    [ObservableProperty] private bool _canGoForward;

    /// <summary>Crée l'écran ; l'horloge est injectée pour fixer « aujourd'hui ».</summary>
    public SlotPickerViewModel(IAvailabilityApi api, IDataSavingSettings dataSaving, TimeProvider? clock = null)
    {
        _api = api;
        _dataSaving = dataSaving;
        _clock = clock ?? TimeProvider.System;
        _windowStart = Today;
    }

    private DateOnly Today => AbidjanTime.DateOf(_clock.GetUtcNow());

    /// <summary>Dernier jour de la fenêtre affichée (inclus), connu dès l'ouverture de la fiche, avant le choix d'un acte (ANO-15-010).</summary>
    public DateOnly WindowEnd => WindowStart.AddDays(WindowDays - 1);

    /// <summary>Actes de la fiche proposés à la réservation en ligne.</summary>
    public ObservableCollection<ActModel> Acts { get; } = [];

    /// <summary>Jours ayant au moins un créneau libre, dans l'ordre.</summary>
    public ItemList<SlotDayModel> Days { get; } = [];

    /// <summary>Prépare l'écran pour un praticien ; avec un seul acte, il est choisi d'office et ses créneaux sont chargés.</summary>
    /// <param name="professionalId">Praticien de la fiche.</param>
    /// <param name="acts">Actes de la fiche ; seuls ceux réservables en ligne sont proposés (D10).</param>
    /// <param name="siteId">Site à filtrer, ou <see langword="null"/> pour tous.</param>
    /// <param name="siteIds">Sites admis (déplacement dans le même établissement), ou <see langword="null"/> pour tous.</param>
    public async Task InitializeAsync(Guid professionalId, IReadOnlyList<ActModel> acts, Guid? siteId = null, IReadOnlyCollection<Guid>? siteIds = null)
    {
        _siteIds = siteIds;
        _professionalId = professionalId;
        _siteId = siteId;
        Acts.Clear();
        foreach (var act in acts.Where(a => a.OnlineBooking))
        {
            Acts.Add(act);
        }

        HasActs = Acts.Count > 0;
        WindowStart = Today;
        WindowDays = _dataSaving.ReducedData ? ReducedDays : DefaultDays;
        ResetResults();
        SelectedAct = null;
        if (Acts.Count == 1)
        {
            await SelectActAsync(Acts[0]);
        }
    }

    /// <summary>Choisit l'acte et (re)charge les créneaux de la fenêtre courante.</summary>
    public async Task SelectActAsync(ActModel act)
    {
        SelectedAct = act;
        WindowStart = Today;
        await LoadAsync();
    }

    /// <summary>Déplace la fenêtre d'autant de jours qu'elle en affiche (7, ou 3 en données réduites), dans les bornes, puis la recharge.</summary>
    /// <param name="step"><c>-1</c> pour les jours précédents, <c>1</c> pour les jours suivants.</param>
    public async Task MoveWindowAsync(int step)
    {
        if (SelectedAct is null || IsLoading || (step < 0 && !CanGoBack) || (step > 0 && !CanGoForward))
        {
            return;
        }

        var target = WindowStart.AddDays(Math.Sign(step) * WindowDays);
        WindowStart = target < Today ? Today : target;
        await LoadAsync();
    }

    /// <summary>Recharge les créneaux de l'acte choisi sur la fenêtre courante (durée recalculée : le mode « données réduites » peut avoir changé ;
    /// une fenêtre passée revient à aujourd'hui).</summary>
    public Task LoadAsync() => LoadAsync(keepDays: false);

    /// <summary>
    /// Relit les créneaux au retour sur la fiche : ceux affichés restent en place jusqu'à la réponse, et rien n'est redessiné s'ils n'ont pas changé
    /// (ANO-17-011). Un échec les retire : un créneau périmé serait faux (D10).
    /// </summary>
    public Task RefreshAsync() => LoadAsync(keepDays: Days.Count > 0 && WindowStart >= Today && WindowDays == (_dataSaving.ReducedData ? ReducedDays : DefaultDays));

    private async Task LoadAsync(bool keepDays)
    {
        if (SelectedAct is not { } act)
        {
            return;
        }

        var generation = ++_generation;
        ClearMessages();
        if (keepDays)
        {
            SelectedSlot = null;
        }
        else
        {
            ResetResults();
        }

        WindowDays = _dataSaving.ReducedData ? ReducedDays : DefaultDays;
        var today = Today;
        if (WindowStart < today)
        {
            WindowStart = today;
        }

        CanGoBack = WindowStart > today;
        CanGoForward = WindowStart.AddDays(WindowDays) < today.AddDays(MaxHorizonDays);
        var from = AbidjanTime.StartOf(WindowStart);
        IsLoading = !keepDays;
        try
        {
            var result = await _api.ListSlotsAsync(_professionalId, act.Id, _siteId, from, from.AddDays(WindowDays));
            if (generation != _generation)
            {
                return;
            }

            if (!result.IsSuccess)
            {
                Days.Clear();
                if (result.Problem!.IsConnectivity())
                {
                    IsOffline = true;
                    return;
                }

                Fail(result.Problem!);
                return;
            }

            Days.ReplaceWith(SlotDayModel.Group((result.Value ?? []).Where(s => _siteIds?.Contains(s.SiteId) != false)));

            HasNoSlots = Days.Count == 0;
        }
        finally
        {
            if (generation == _generation)
            {
                IsLoading = false;
            }
        }
    }

    /// <summary>Retient le créneau choisi ; la page ouvre alors le récapitulatif.</summary>
    public void SelectSlot(SlotModel slot) => SelectedSlot = slot;

    partial void OnSelectedActChanged(ActModel? value) => SelectedSlot = null;

    private void ResetResults()
    {
        Days.Clear();
        SelectedSlot = null;
        IsOffline = false;
        HasNoSlots = false;
    }
}
