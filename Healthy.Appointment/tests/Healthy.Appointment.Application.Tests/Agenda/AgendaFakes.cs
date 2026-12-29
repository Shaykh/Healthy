using Healthy.Appointment.Application.Agenda;
using Healthy.Appointment.Application.Booking;
using Healthy.Appointment.Domain.Agenda;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.IntegrationEvents;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Healthy.Appointment.Application.Tests.Agenda;

/// <summary>Contexte d'établissement de test : sert à la fois de <see cref="IEstablishmentContext"/> et de <see cref="IEstablishmentContextAccessor"/> (pile de contextes).</summary>
public sealed class TestEstablishmentContext : IEstablishmentContext, IEstablishmentContextAccessor
{
    private readonly Stack<(Guid? Establishment, Guid? Patient)> _stack = new();

    public Guid? EstablishmentId { get; private set; }

    public Guid? PatientId { get; private set; }

    public IDisposable Use(Guid? establishmentId, Guid? patientId = null)
    {
        _stack.Push((EstablishmentId, PatientId));
        EstablishmentId = establishmentId;
        PatientId = patientId;
        return new Restore(this);
    }

    private sealed class Restore(TestEstablishmentContext owner) : IDisposable
    {
        public void Dispose() => (owner.EstablishmentId, owner.PatientId) = owner._stack.Pop();
    }
}

/// <summary>Utilisateur de test : identifiant professionnel et rôles de l'établissement actif.</summary>
public sealed class TestUser(Guid? professionalId, params string[] roles) : ICurrentUser
{
    public bool IsAuthenticated => true;
    public string? Subject => "kc-test";
    public string? Email => null;
    public Guid? PatientId => null;
    public Guid? ProfessionalId => professionalId;
    public IReadOnlySet<string> RealmRoles { get; } = new HashSet<string>();
    public IReadOnlySet<string> PlatformRoles { get; } = new HashSet<string>();
    public IReadOnlySet<string> ActiveEstablishmentRoles { get; } = new HashSet<string>(roles);
}

/// <summary>Horloge de test : fixe, avançable par <see cref="Advance"/> (passage du temps de la tâche horaire).</summary>
public sealed class FixedTimeProvider(DateTime utcNow) : TimeProvider
{
    private DateTime _now = utcNow;

    /// <summary>Avance l'horloge.</summary>
    public void Advance(TimeSpan duration) => _now += duration;

    public override DateTimeOffset GetUtcNow() => new(DateTime.SpecifyKind(_now, DateTimeKind.Utc));
}

/// <summary>Unité de travail de test : compte les enregistrements et peut lever une exception de contrainte d'exclusion.</summary>
public sealed class FakeUnitOfWork : IUnitOfWork
{
    public int Saves { get; private set; }

    public Exception? ThrowOnSave { get; set; }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        if (ThrowOnSave is { } exception)
            throw exception;

        Saves++;
        return Task.CompletedTask;
    }
}

/// <summary>Verrou consultatif de test : compte les prises et les libérations.</summary>
public sealed class FakeProfessionalLock : IProfessionalLock
{
    public int Acquired { get; private set; }

    public int Released { get; private set; }

    public Task<IAsyncDisposable> AcquireAsync(Guid professionalId, CancellationToken cancellationToken = default)
    {
        Acquired++;
        return Task.FromResult<IAsyncDisposable>(new Release(this));
    }

    private sealed class Release(FakeProfessionalLock owner) : IAsyncDisposable
    {
        public ValueTask DisposeAsync()
        {
            owner.Released++;
            return ValueTask.CompletedTask;
        }
    }
}

/// <summary>Vue système de test : plages de tous les établissements.</summary>
public sealed class FakeWindowsReader(FakeAgendaRepository repository) : IProfessionalWindowsReader
{
    public Task<IReadOnlyList<AvailabilityWindow>> ListAsync(Guid professionalId, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<AvailabilityWindow>>(repository.AllRules
            .Where(r => r.ProfessionalId == professionalId)
            .Select(r => new AvailabilityWindow(r.ProfessionalId, r.EstablishmentId, r.Weekday, r.StartTime, r.EndTime, r.ValidFrom, r.ValidTo))
            .ToList());

    public Task<IReadOnlyList<(DateTime Start, DateTime End)>> ListOccupiedPeriodsAsync(Guid professionalId, DateTime from, DateTime to, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<(DateTime Start, DateTime End)>>(repository.AllOccupied
            .Where(s => s.ProfessionalId == professionalId && s.Overlaps(from, to))
            .Select(s => (s.Start, s.End))
            .ToList());

    public Task<IReadOnlyList<(Guid EstablishmentId, Guid ProfessionalId)>> ListProfessionalEstablishmentsAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<(Guid EstablishmentId, Guid ProfessionalId)>>(repository.AllRules.Select(r => (r.EstablishmentId, r.ProfessionalId)).Distinct().ToList());
}

/// <summary>Dépôt en mémoire qui imite la RLS : chaque lecture est limitée à l'établissement du contexte (sauf l'état transverse du professionnel).</summary>
public sealed class FakeAgendaRepository(TestEstablishmentContext context) : IAgendaRepository
{
    public List<AvailabilityRule> AllRules { get; } = [];
    public List<OccupiedSlot> AllOccupied { get; } = [];
    public List<AgendaAct> AllActs { get; } = [];
    public List<AgendaPractitioner> AllMemberships { get; } = [];
    public List<ProfessionalState> AllStates { get; } = [];
    public List<BookingSettings> AllSettings { get; } = [];
    public List<AgendaSite> AllSites { get; } = [];
    public List<NextAvailability> AllNextAvailabilities { get; } = [];

    private bool Mine(Guid establishmentId) => context.EstablishmentId == establishmentId;

    public Task<AvailabilityRule?> GetRuleAsync(Guid ruleId, CancellationToken cancellationToken = default) =>
        Task.FromResult(AllRules.FirstOrDefault(r => r.Id == ruleId && Mine(r.EstablishmentId)));

    public Task<IReadOnlyList<AvailabilityRule>> ListRulesAsync(IReadOnlyCollection<Guid>? professionalIds, Guid? siteId, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<AvailabilityRule>>(AllRules
            .Where(r => Mine(r.EstablishmentId) && (professionalIds is null || professionalIds.Contains(r.ProfessionalId)) && (siteId is null || r.SiteId == siteId))
            .ToList());

    public Task AddRuleAsync(AvailabilityRule rule, CancellationToken cancellationToken = default)
    {
        AllRules.Add(rule);
        return Task.CompletedTask;
    }

    public void RemoveRule(AvailabilityRule rule) => AllRules.Remove(rule);

    public Task<OccupiedSlot?> GetOccupiedAsync(Guid id, CancellationToken cancellationToken = default) =>
        Task.FromResult(AllOccupied.FirstOrDefault(s => s.Id == id && Mine(s.EstablishmentId)));

    public Task<IReadOnlyList<OccupiedSlot>> ListOccupiedAsync(Guid professionalId, DateTime from, DateTime to, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<OccupiedSlot>>(AllOccupied.Where(s => Mine(s.EstablishmentId) && s.ProfessionalId == professionalId && s.Overlaps(from, to)).ToList());

    public Task AddOccupiedAsync(OccupiedSlot slot, CancellationToken cancellationToken = default)
    {
        AllOccupied.Add(slot);
        return Task.CompletedTask;
    }

    public void RemoveOccupied(OccupiedSlot slot) => AllOccupied.Remove(slot);

    public Task<AgendaAct?> GetActAsync(Guid actId, CancellationToken cancellationToken = default) =>
        Task.FromResult(AllActs.FirstOrDefault(a => a.Id == actId && Mine(a.EstablishmentId)));

    public Task<IReadOnlyList<AgendaAct>> ListActsAsync(Guid professionalId, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<AgendaAct>>(AllActs.Where(a => Mine(a.EstablishmentId) && a.ProfessionalId == professionalId && !a.Deleted).ToList());

    public Task<IReadOnlyList<AgendaAct>> ListActsAsync(IReadOnlyCollection<Guid>? professionalIds, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<AgendaAct>>(AllActs.Where(a => Mine(a.EstablishmentId) && !a.Deleted && (professionalIds is null || professionalIds.Contains(a.ProfessionalId))).ToList());

    public Task<IReadOnlyList<AgendaPractitioner>> ListMembershipsAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<AgendaPractitioner>>(AllMemberships.Where(m => Mine(m.EstablishmentId)).ToList());

    public Task<IReadOnlyList<AgendaSite>> ListSitesAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<AgendaSite>>(AllSites.Where(s => Mine(s.EstablishmentId)).ToList());

    public Task<IReadOnlyList<ProfessionalState>> ListProfessionalStatesAsync(IReadOnlyCollection<Guid> professionalIds, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<ProfessionalState>>(AllStates.Where(s => professionalIds.Contains(s.Id)).ToList());

    public Task AddActAsync(AgendaAct act, CancellationToken cancellationToken = default)
    {
        AllActs.Add(act);
        return Task.CompletedTask;
    }

    public Task<AgendaPractitioner?> GetMembershipAsync(Guid membershipId, CancellationToken cancellationToken = default) =>
        Task.FromResult(AllMemberships.FirstOrDefault(m => m.Id == membershipId && Mine(m.EstablishmentId)));

    public Task<IReadOnlyList<AgendaPractitioner>> ListMembershipsAsync(Guid professionalId, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<AgendaPractitioner>>(AllMemberships.Where(m => Mine(m.EstablishmentId) && m.ProfessionalId == professionalId).ToList());

    public Task AddMembershipAsync(AgendaPractitioner membership, CancellationToken cancellationToken = default)
    {
        AllMemberships.Add(membership);
        return Task.CompletedTask;
    }

    public Task<ProfessionalState?> GetProfessionalStateAsync(Guid professionalId, CancellationToken cancellationToken = default) =>
        Task.FromResult(AllStates.FirstOrDefault(s => s.Id == professionalId));

    public Task AddProfessionalStateAsync(ProfessionalState state, CancellationToken cancellationToken = default)
    {
        AllStates.Add(state);
        return Task.CompletedTask;
    }

    public Task<BookingSettings?> GetSettingsAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(AllSettings.FirstOrDefault(s => Mine(s.EstablishmentId)));

    public Task AddSettingsAsync(BookingSettings settings, CancellationToken cancellationToken = default)
    {
        AllSettings.Add(settings);
        return Task.CompletedTask;
    }

    public Task<AgendaSite?> GetSiteAsync(Guid siteId, CancellationToken cancellationToken = default) =>
        Task.FromResult(AllSites.FirstOrDefault(s => s.Id == siteId && Mine(s.EstablishmentId)));

    public Task AddSiteAsync(AgendaSite site, CancellationToken cancellationToken = default)
    {
        AllSites.Add(site);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<OccupiedSlot>> ListBlocksAsync(IReadOnlyCollection<Guid>? professionalIds, DateTime from, DateTime to, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<OccupiedSlot>>(AllOccupied
            .Where(s => Mine(s.EstablishmentId) && s.State == OccupiedSlot.BlockedState && (professionalIds is null || professionalIds.Contains(s.ProfessionalId)) && s.Overlaps(from, to))
            .OrderBy(s => s.Start)
            .ToList());

    public Task<IReadOnlyList<OccupiedSlot>> ListAllBlocksAsync(Guid professionalId, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<OccupiedSlot>>(AllOccupied.Where(s => Mine(s.EstablishmentId) && s.State == OccupiedSlot.BlockedState && s.ProfessionalId == professionalId).ToList());

    public Task<IReadOnlyList<NextAvailability>> ListNextAvailabilitiesAsync(Guid professionalId, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<NextAvailability>>(AllNextAvailabilities.Where(n => Mine(n.EstablishmentId) && n.ProfessionalId == professionalId).ToList());

    public Task<IReadOnlyList<Guid>> ListProfessionalsWithPublishedValueAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Guid>>(AllNextAvailabilities.Where(n => Mine(n.EstablishmentId) && n.NextAvailableAt != null).Select(n => n.ProfessionalId).Distinct().ToList());

    public Task AddNextAvailabilityAsync(NextAvailability availability, CancellationToken cancellationToken = default)
    {
        AllNextAvailabilities.Add(availability);
        return Task.CompletedTask;
    }
}

/// <summary>Outbox de test : garde les événements mis en file.</summary>
public sealed class FakeOutboxWriter : IOutboxWriter
{
    public List<(string RoutingKey, IntegrationEvent Event)> Events { get; } = [];

    public Task EnqueueAsync<TEvent>(string routingKey, TEvent integrationEvent, CancellationToken cancellationToken = default)
        where TEvent : IntegrationEvent
    {
        Events.Add((routingKey, integrationEvent));
        return Task.CompletedTask;
    }
}

/// <summary>Monde de test : deux établissements, un praticien membre de chacun, des sites et des actes (30 et 45 minutes), les services réels de l'agenda branchés sur des fakes.</summary>
public sealed class AgendaWorld
{
    public static readonly DateTime Now = new(2026, 12, 14, 6, 0, 0, DateTimeKind.Utc);

    public Guid Clinic { get; } = Guid.NewGuid();
    public Guid Cabinet { get; } = Guid.NewGuid();
    public Guid Professional { get; } = Guid.NewGuid();
    public Guid Colleague { get; } = Guid.NewGuid();
    public Guid ClinicSite { get; } = Guid.NewGuid();
    public Guid CabinetSite { get; } = Guid.NewGuid();
    public Guid Act30 { get; } = Guid.NewGuid();
    public Guid Act45 { get; } = Guid.NewGuid();

    public TestEstablishmentContext Context { get; } = new();
    public FakeAgendaRepository Repository { get; }
    public FakeWindowsReader Windows { get; }
    public FakeProfessionalLock Lock { get; } = new();
    public FakeUnitOfWork UnitOfWork { get; } = new();
    /// <summary>Unité de travail propre au recalcul : les enregistrements du handler testé restent comptés par <see cref="UnitOfWork"/>.</summary>
    public FakeUnitOfWork RecalcUnitOfWork { get; } = new();
    public FakeOutboxWriter Outbox { get; } = new();
    /// <summary>Réglages du paiement en ligne : désactivé par défaut, activable par le test.</summary>
    public IOptions<BookingOptions> Booking { get; } = Microsoft.Extensions.Options.Options.Create(new BookingOptions());
    public NextAvailabilityRecalculator Recalculator { get; private set; } = null!;
    public FixedTimeProvider Clock { get; } = new(Now);
    public IOptions<AgendaOptions> Options { get; } = Microsoft.Extensions.Options.Options.Create(new AgendaOptions());

    public AgendaWorld()
    {
        Repository = new FakeAgendaRepository(Context);
        Windows = new FakeWindowsReader(Repository);
        Recalculator = new NextAvailabilityRecalculator(Repository, Windows, Context, Context, Outbox, RecalcUnitOfWork, Options, Booking, Clock, NullLogger<NextAvailabilityRecalculator>.Instance);
        foreach (var (establishment, site) in new[] { (Clinic, ClinicSite), (Cabinet, CabinetSite) })
        {
            Repository.AllSites.Add(AgendaSite.Create(site, establishment, "Site", true, Now));
            Repository.AllMemberships.Add(AgendaPractitioner.Create(Guid.NewGuid(), establishment, Professional, ["practitioner"], "active", Now));
            Repository.AllMemberships.Add(AgendaPractitioner.Create(Guid.NewGuid(), establishment, Colleague, ["practitioner"], "active", Now));
        }

        Repository.AllActs.Add(AgendaAct.Create(Act30, Clinic, Professional, "Consultation", 30, true, false, Now));
        Repository.AllActs.Add(AgendaAct.Create(Act45, Clinic, Professional, "Suivi", 45, true, false, Now));
    }

    /// <summary>Accès à l'agenda pour l'utilisateur donné, dans l'établissement donné.</summary>
    public AgendaAccess AccessFor(Guid establishment, TestUser user)
    {
        Context.Use(establishment);
        return new AgendaAccess(Context, user, Repository);
    }

    /// <summary>Ajoute une plage directement (sans contrôle) dans l'établissement donné.</summary>
    public AvailabilityRule AddRule(Guid establishment, Guid site, int weekday, string start, string end, Guid[] acts, bool online = true, DateOnly? from = null, DateOnly? to = null)
    {
        var rule = AvailabilityRule.Create(establishment, Professional, site, weekday, TimeOnly.Parse(start), TimeOnly.Parse(end), acts, online, from, to).Value;
        Repository.AllRules.Add(rule);
        return rule;
    }
}
