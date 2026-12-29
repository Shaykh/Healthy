using Healthy.Appointment.Application.Booking;
using Healthy.Appointment.Domain.Agenda;
using Healthy.Appointment.Domain.Booking;
using Healthy.Appointment.Domain.Repositories;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Domain.Events;
using Microsoft.Extensions.Logging;
using AppointmentAggregate = Healthy.Appointment.Domain.Aggregates.Appointment;

namespace Healthy.Appointment.Application.Tests.Agenda;

/// <summary>Patient connecté de test (claim <c>patient_id</c>).</summary>
public sealed class TestPatientUser(Guid patientId) : ICurrentUser
{
    public bool IsAuthenticated => true;
    public string? Subject => "kc-patient-" + patientId;
    public string? Email => null;
    public Guid? PatientId => patientId;
    public Guid? ProfessionalId => null;
    public IReadOnlySet<string> RealmRoles { get; } = new HashSet<string> { "patient" };
    public IReadOnlySet<string> PlatformRoles { get; } = new HashSet<string>();
    public IReadOnlySet<string> ActiveEstablishmentRoles { get; } = new HashSet<string>();
}

/// <summary>Responsables de test : sert de lecteur de délégations et de répertoire des personnes à charge.</summary>
public sealed class FakeGuardianships : IGuardianshipReader, IGuardianshipDirectory
{
    private readonly List<(Guid Guardian, Guid Dependent)> _links = [];

    public void Add(Guid guardian, Guid dependent) => _links.Add((guardian, dependent));

    public Task<bool> IsGuardianAsync(Guid guardianPatientId, Guid patientId, CancellationToken cancellationToken = default) =>
        Task.FromResult(_links.Contains((guardianPatientId, patientId)));

    public Task<bool> IsLegalRepresentativeAsync(Guid guardianPatientId, Guid patientId, CancellationToken cancellationToken = default) =>
        Task.FromResult(_links.Contains((guardianPatientId, patientId)));

    public Task<IReadOnlyList<Guid>> ListDependentIdsAsync(Guid guardianPatientId, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Guid>>(_links.Where(l => l.Guardian == guardianPatientId).Select(l => l.Dependent).ToList());
}

/// <summary>Consentements et profils projetés, en mémoire.</summary>
public sealed class FakeBookingEligibilityRepository : IBookingEligibilityRepository
{
    public List<BookingConsent> Consents { get; } = [];
    public List<BookingProfile> Profiles { get; } = [];

    /// <summary>Patient avec consentement en vigueur et profil complet.</summary>
    public void Allow(Guid patientId)
    {
        Consents.Add(new BookingConsent { ConsentId = Guid.NewGuid(), PatientId = patientId });
        Profiles.Add(new BookingProfile { PatientId = patientId, MissingFields = [] });
    }

    public void Revoke(Guid patientId) => Consents.Where(c => c.PatientId == patientId).ToList().ForEach(c => c.Revoked = true);

    public BookingProfile Profile(Guid patientId) => Profiles.Single(p => p.PatientId == patientId);

    public Task<bool> HasActiveConsentAsync(Guid patientId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Consents.Any(c => c.PatientId == patientId && !c.Revoked));

    public Task<BookingConsent?> GetConsentAsync(Guid consentId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Consents.SingleOrDefault(c => c.ConsentId == consentId));

    public Task AddConsentAsync(BookingConsent consent, CancellationToken cancellationToken = default)
    {
        Consents.Add(consent);
        return Task.CompletedTask;
    }

    public Task RemoveConsentsAsync(Guid patientId, CancellationToken cancellationToken = default)
    {
        Consents.RemoveAll(c => c.PatientId == patientId);
        return Task.CompletedTask;
    }

    public Task<BookingProfile?> GetProfileAsync(Guid patientId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Profiles.SingleOrDefault(p => p.PatientId == patientId));

    public Task AddProfileAsync(BookingProfile profile, CancellationToken cancellationToken = default)
    {
        Profiles.Add(profile);
        return Task.CompletedTask;
    }
}

/// <summary>Contrôle ABAC de test : <c>self</c>, <c>self-or-guardian</c> (par <see cref="FakeGuardianships"/>) et <c>active-establishment</c>.</summary>
public sealed class FakeAccessGuard(ICurrentUser user, FakeGuardianships guardianships, TestEstablishmentContext context) : IAccessGuard
{
    public Result IsSelf(Guid patientId) => user.PatientId == patientId ? Result.Success() : Result.Failure(AccessGuardErrors.OutOfScope);

    public Result IsSelfProfessional(Guid professionalId) => user.ProfessionalId == professionalId ? Result.Success() : Result.Failure(AccessGuardErrors.OutOfScope);

    public async Task<Result> IsSelfOrGuardianAsync(Guid patientId, CancellationToken cancellationToken = default)
    {
        if (user.PatientId is not { } caller)
            return Result.Failure(AccessGuardErrors.OutOfScope);

        return caller == patientId || await guardianships.IsGuardianAsync(caller, patientId, cancellationToken) ? Result.Success() : Result.Failure(AccessGuardErrors.OutOfScope);
    }

    public Result IsActiveEstablishment(Guid establishmentId) =>
        context.EstablishmentId == establishmentId ? Result.Success() : Result.Failure(AccessGuardErrors.OutOfScope);

    public Result IsOwnAgenda(Guid professionalId) => throw new NotSupportedException();
}

/// <summary>Verrou par patient de test.</summary>
public sealed class FakePatientLock : IPatientLock
{
    public int Acquired { get; private set; }

    public int Released { get; private set; }

    public Task<IAsyncDisposable> AcquireAsync(Guid patientId, CancellationToken cancellationToken = default)
    {
        Acquired++;
        return Task.FromResult<IAsyncDisposable>(new Release(this));
    }

    private sealed class Release(FakePatientLock owner) : IAsyncDisposable
    {
        public ValueTask DisposeAsync()
        {
            owner.Released++;
            return ValueTask.CompletedTask;
        }
    }
}

/// <summary>Portée système de test : compte les ouvertures et garde les motifs.</summary>
public sealed class FakeSystemAccess : IAppointmentSystemAccess
{
    public List<AppointmentSystemReason> Opened { get; } = [];

    public bool IsActive { get; private set; }

    public IDisposable Begin(AppointmentSystemReason reason)
    {
        Opened.Add(reason);
        IsActive = true;
        return new Close(this);
    }

    private sealed class Close(FakeSystemAccess owner) : IDisposable
    {
        public void Dispose() => owner.IsActive = false;
    }
}

/// <summary>Rendez-vous en mémoire ; la portée (RLS) est vérifiée par les tests d'intégration, ici seul l'établissement filtre les lectures d'agenda.</summary>
public sealed class FakeAppointmentRepository(TestEstablishmentContext context) : IAppointmentRepository
{
    public List<AppointmentAggregate> All { get; } = [];

    public Task AddAsync(AppointmentAggregate appointment, CancellationToken cancellationToken = default)
    {
        All.Add(appointment);
        return Task.CompletedTask;
    }

    public Task<AppointmentAggregate?> GetAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult(All.FirstOrDefault(a => a.Id == id));

    public Task<(IReadOnlyList<AppointmentAggregate> Items, int TotalCount)> ListForPatientsAsync(
        IReadOnlyCollection<Guid> patientIds, bool upcoming, DateTime now, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var query = All.Where(a => patientIds.Contains(a.PatientId));
        query = upcoming ? query.Where(a => a.IsActive && a.Start > now).OrderBy(a => a.Start) : query.Where(a => !a.IsActive || a.Start <= now).OrderByDescending(a => a.Start);
        var list = query.ToList();
        return Task.FromResult<(IReadOnlyList<AppointmentAggregate>, int)>((list.Skip((page - 1) * pageSize).Take(pageSize).ToList(), list.Count));
    }

    public Task<int> CountUpcomingActiveAsync(Guid patientId, Guid professionalId, DateTime now, CancellationToken cancellationToken = default) =>
        Task.FromResult(All.Count(a => a.PatientId == patientId && a.ProfessionalId == professionalId && a.IsActive && a.Start > now));

    public Task<bool> HasActiveOverlapAsync(Guid patientId, DateTime start, DateTime end, Guid? excludeId, CancellationToken cancellationToken = default) =>
        Task.FromResult(All.Any(a => a.PatientId == patientId && a.IsActive && a.Id != excludeId && a.Start < end && start < a.End));

    public Task<IReadOnlyList<AppointmentAggregate>> ListByRangeAsync(IReadOnlyCollection<Guid>? professionalIds, DateTime from, DateTime to, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<AppointmentAggregate>>(All
            .Where(a => a.EstablishmentId == context.EstablishmentId && (professionalIds is null || professionalIds.Contains(a.ProfessionalId)) && a.Start < to && from < a.End)
            .OrderBy(a => a.Start).ToList());

    public Task<IReadOnlyList<(Guid AppointmentId, Guid EstablishmentId)>> ListExpiredHoldsAsync(DateTime now, int batchSize, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<(Guid, Guid)>>(All.Where(a => a.Status == AppointmentStatus.PendingPayment && a.HoldExpiresAt <= now)
            .OrderBy(a => a.HoldExpiresAt).Take(batchSize).Select(a => (a.Id, a.EstablishmentId)).ToList());

    public Task<IReadOnlyList<AppointmentAggregate>> ListUpcomingActiveAsync(Guid? professionalId, DateTime now, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<AppointmentAggregate>>(All
            .Where(a => a.EstablishmentId == context.EstablishmentId && a.IsActive && a.Start > now && (professionalId is null || a.ProfessionalId == professionalId))
            .OrderBy(a => a.Start).ToList());

    public Task<IReadOnlyList<Guid>> ListEstablishmentsOfPatientAsync(Guid patientId, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Guid>>(All.Where(a => a.PatientId == patientId).Select(a => a.EstablishmentId).Distinct().ToList());

    public Task<IReadOnlyList<AppointmentAggregate>> ListOfPatientAsync(Guid patientId, Guid establishmentId, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<AppointmentAggregate>>(All.Where(a => a.PatientId == patientId && a.EstablishmentId == establishmentId).OrderBy(a => a.Start).ToList());

    public Task<IReadOnlyList<Guid>> ListEstablishmentsWithUpcomingActiveAsync(Guid professionalId, DateTime now, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Guid>>(All.Where(a => a.ProfessionalId == professionalId && a.IsActive && a.Start > now).Select(a => a.EstablishmentId).Distinct().ToList());
}

/// <summary>Fiches publiées de test.</summary>
public sealed class FakeListingRepository : IListingRepository
{
    public List<ListingEntry> All { get; } = [];

    public Task<ListingEntry?> GetAsync(string kind, Guid targetId, CancellationToken cancellationToken = default) =>
        Task.FromResult(All.FirstOrDefault(l => l.Kind == kind && l.TargetId == targetId));

    public Task AddAsync(ListingEntry entry, CancellationToken cancellationToken = default)
    {
        All.Add(entry);
        return Task.CompletedTask;
    }
}

/// <summary>Liste d'attente de test.</summary>
public sealed class FakeWaitlistRepository : IWaitlistRepository
{
    public List<WaitlistEntry> Entries { get; } = [];

    public List<WaitlistOffer> Offers { get; } = [];

    public Task AddAsync(WaitlistEntry entry, CancellationToken cancellationToken = default)
    {
        Entries.Add(entry);
        return Task.CompletedTask;
    }

    public Task AddOfferAsync(WaitlistOffer offer, CancellationToken cancellationToken = default)
    {
        Offers.Add(offer);
        return Task.CompletedTask;
    }

    public Task<WaitlistEntry?> GetEntryAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult(Entries.FirstOrDefault(e => e.Id == id));

    public Task<IReadOnlyList<WaitlistEntry>> ListActiveEntriesAsync(IReadOnlyCollection<Guid> patientIds, DateTime now, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<WaitlistEntry>>(Entries.Where(e => patientIds.Contains(e.PatientId) && e.IsActiveAt(now)).OrderByDescending(e => e.CreatedAt).ToList());

    public Task<WaitlistEntry?> GetActiveEntryAsync(Guid patientId, Guid professionalId, DateTime now, CancellationToken cancellationToken = default) =>
        Task.FromResult(Entries.FirstOrDefault(e => e.PatientId == patientId && e.ProfessionalId == professionalId && e.IsActiveAt(now)));

    public Task<WaitlistOffer?> GetOfferAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult(Offers.FirstOrDefault(o => o.Id == id));

    public Task<WaitlistOffer?> GetConsumedOfferAsync(Guid patientId, Guid slotId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Offers.LastOrDefault(o => o.PatientId == patientId && o.SlotId == slotId && o.Status == WaitlistOffer.ConsumedStatus));

    public Task<WaitlistEntry?> GetStoredActiveEntryAsync(Guid patientId, Guid professionalId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Entries.FirstOrDefault(e => e.PatientId == patientId && e.ProfessionalId == professionalId && e.Status == WaitlistEntry.ActiveStatus));

    public Task<IReadOnlyList<WaitlistEntry>> ListStoredActiveEntriesAsync(Guid patientId, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<WaitlistEntry>>(Entries.Where(e => e.PatientId == patientId && e.Status == WaitlistEntry.ActiveStatus).ToList());

    public Task<IReadOnlyList<WaitlistOffer>> ListOpenOffersForSlotAsync(Guid slotId, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<WaitlistOffer>>(Offers.Where(o => o.SlotId == slotId && o.Status == WaitlistOffer.OpenStatus).ToList());

    public Task<IReadOnlyList<WaitlistOffer>> ListOpenOffersOfPatientAsync(Guid patientId, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<WaitlistOffer>>(Offers.Where(o => o.PatientId == patientId && o.Status == WaitlistOffer.OpenStatus).ToList());

    public Task<IReadOnlyList<WaitlistEntry>> ListCandidatesAsync(Guid professionalId, DateTime start, Guid slotId, Guid releaseId, DateTime now, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<WaitlistEntry>>(Entries
            .Where(e => e.ProfessionalId == professionalId && e.IsActiveAt(now) && e.Wants(start) && !Offers.Any(o => o.EntryId == e.Id && o.SlotId == slotId && o.ReleaseId == releaseId))
            .OrderBy(e => e.CreatedAt).ToList());

    public Task<IReadOnlyList<WaitlistOffer>> ClaimExpiredOffersAsync(DateTime now, int limit, IReadOnlyCollection<Guid> excluded, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<WaitlistOffer>>(Offers.Where(o => o.Status == WaitlistOffer.OpenStatus && o.ExpiresAt <= now && !excluded.Contains(o.Id)).Take(limit).ToList());
}

/// <summary>Porte transactionnelle de test : exécute le travail tel quel.</summary>
public sealed class FakeWaitlistOfferGate : IWaitlistOfferGate
{
    public Task<int> RunAsync(Func<CancellationToken, Task<int>> work, CancellationToken cancellationToken = default) => work(cancellationToken);

    public Task UseEstablishmentAsync(Guid establishmentId, CancellationToken cancellationToken = default) => Task.CompletedTask;
}

/// <summary>Répartiteur de test : route chaque événement de domaine vers le gestionnaire réel qui écrit dans l'outbox de test.</summary>
public sealed class RoutingDomainEventDispatcher(FakeOutboxWriter outbox, ILoggerFactory? loggerFactory = null) : IDomainEventDispatcher
{
    private readonly ILoggerFactory _loggers = loggerFactory ?? Microsoft.Extensions.Logging.Abstractions.NullLoggerFactory.Instance;

    public async Task DispatchAsync<T>(T domainEvent, CancellationToken cancellationToken = default) where T : IDomainEvent
    {
        switch (domainEvent)
        {
            case Healthy.Appointment.Domain.Events.AppointmentBookedEvent booked:
                await new Healthy.Appointment.Application.DomainEvents.Handlers.AppointmentBookedEventHandler(outbox, _loggers.CreateLogger<Healthy.Appointment.Application.DomainEvents.Handlers.AppointmentBookedEventHandler>()).HandleAsync(booked, cancellationToken);
                break;
            case Healthy.Appointment.Domain.Events.AppointmentCancelledEvent cancelled:
                await new Healthy.Appointment.Application.DomainEvents.Handlers.AppointmentCancelledEventHandler(outbox, _loggers.CreateLogger<Healthy.Appointment.Application.DomainEvents.Handlers.AppointmentCancelledEventHandler>()).HandleAsync(cancelled, cancellationToken);
                break;
            case Healthy.Appointment.Domain.Events.AppointmentRescheduledEvent rescheduled:
                await new Healthy.Appointment.Application.DomainEvents.Handlers.AppointmentRescheduledEventHandler(outbox, _loggers.CreateLogger<Healthy.Appointment.Application.DomainEvents.Handlers.AppointmentRescheduledEventHandler>()).HandleAsync(rescheduled, cancellationToken);
                break;
            case Healthy.Appointment.Domain.Events.AppointmentPaymentRequestedEvent requested:
                await new Healthy.Appointment.Application.DomainEvents.Handlers.AppointmentPaymentRequestedEventHandler(outbox, _loggers.CreateLogger<Healthy.Appointment.Application.DomainEvents.Handlers.AppointmentPaymentRequestedEventHandler>()).HandleAsync(requested, cancellationToken);
                break;
            case Healthy.Appointment.Domain.Events.AppointmentExpiredEvent expired:
                await new Healthy.Appointment.Application.DomainEvents.Handlers.AppointmentExpiredEventHandler(outbox, _loggers.CreateLogger<Healthy.Appointment.Application.DomainEvents.Handlers.AppointmentExpiredEventHandler>()).HandleAsync(expired, cancellationToken);
                break;
            case Healthy.Appointment.Domain.Events.AppointmentPaymentUnappliedEvent unapplied:
                await new Healthy.Appointment.Application.DomainEvents.Handlers.AppointmentPaymentUnappliedEventHandler(outbox, _loggers.CreateLogger<Healthy.Appointment.Application.DomainEvents.Handlers.AppointmentPaymentUnappliedEventHandler>()).HandleAsync(unapplied, cancellationToken);
                break;
            default:
                throw new InvalidOperationException($"No handler for {domainEvent.GetType().Name}.");
        }
    }

    public async Task DispatchAsync(IEnumerable<IDomainEvent> domainEvents, CancellationToken cancellationToken = default)
    {
        foreach (var domainEvent in domainEvents)
            await DispatchAsync<IDomainEvent>(domainEvent, cancellationToken);
    }
}

/// <summary>Fabrique de journaux de test : garde chaque message formaté et chaque valeur structurée, pour prouver qu'un texte n'est jamais journalisé.</summary>
public sealed class CapturingLoggerFactory : ILoggerFactory
{
    public List<string> Lines { get; } = [];

    public void AddProvider(ILoggerProvider provider)
    {
    }

    public ILogger CreateLogger(string categoryName) => new CapturingLogger(Lines);

    public void Dispose()
    {
    }

    private sealed class CapturingLogger(List<string> lines) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            lines.Add(formatter(state, exception));
            if (state is IEnumerable<KeyValuePair<string, object?>> values)
                lines.AddRange(values.Select(v => $"{v.Key}={v.Value}"));
            if (exception is not null)
                lines.Add(exception.ToString());
        }
    }
}

/// <summary>Fabriques des gestionnaires de l'agenda dont les dépendances ont grandi à l'itération 16 (fiches publiées, rendez-vous, suspension) ; les tests de l'itération 15 les utilisent avec des fakes vides.</summary>
public static class AgendaHandlers
{
    /// <summary>Fiches publiées du praticien et des deux établissements du monde.</summary>
    public static FakeListingRepository Published(AgendaWorld world)
    {
        var listings = new FakeListingRepository();
        listings.All.Add(new ListingEntry { Kind = ListingEntry.ProfessionalKind, TargetId = world.Professional, DisplayName = "Dr", Published = true, LastEventAt = AgendaWorld.Now });
        listings.All.Add(new ListingEntry { Kind = ListingEntry.EstablishmentKind, TargetId = world.Clinic, DisplayName = "Clinique", Published = true, LastEventAt = AgendaWorld.Now });
        listings.All.Add(new ListingEntry { Kind = ListingEntry.EstablishmentKind, TargetId = world.Cabinet, DisplayName = "Cabinet", Published = true, LastEventAt = AgendaWorld.Now });
        return listings;
    }

    /// <summary>Gestionnaire de suspension d'un praticien avec un annuleur de rendez-vous réel sur des fakes.</summary>
    public static Healthy.Appointment.Application.IntegrationEvents.ProfessionalSuspendedIntegrationEventHandler Suspension(
        AgendaWorld world, FakeAppointmentRepository? appointments = null, FakeSystemAccess? systemAccess = null)
    {
        appointments ??= new FakeAppointmentRepository(world.Context);
        var canceller = new Healthy.Appointment.Application.Booking.UpcomingAppointmentsCanceller(
            appointments, world.Repository, new RoutingDomainEventDispatcher(world.Outbox), world.UnitOfWork, world.Clock,
            Microsoft.Extensions.Logging.Abstractions.NullLogger<Healthy.Appointment.Application.Booking.UpcomingAppointmentsCanceller>.Instance);
        return new(
            world.Repository, appointments, world.UnitOfWork, world.Recalculator, world.Context, systemAccess ?? new FakeSystemAccess(), canceller, world.Clock,
            Microsoft.Extensions.Logging.Abstractions.NullLogger<Healthy.Appointment.Application.IntegrationEvents.ProfessionalSuspendedIntegrationEventHandler>.Instance);
    }
}
