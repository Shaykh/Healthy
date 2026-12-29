using System.Diagnostics.Metrics;
using Healthy.Notification.Application.Appointments;
using Healthy.Notification.Application.IntegrationEvents;
using Healthy.Notification.Application.Sms;
using Healthy.Notification.Domain.Entities;
using Healthy.Notification.Domain.Repositories;
using Healthy.Notification.Domain.Scheduling;
using Healthy.Shared.Application.Common;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Application.Identity;
using Healthy.Shared.IntegrationEvents;
using Healthy.Shared.IntegrationEvents.Appointment;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Healthy.Notification.Application.Tests;

/// <summary>Horloge réglable.</summary>
internal sealed class FakeClock(DateTime now) : TimeProvider
{
    public DateTime Now { get; set; } = now;

    public override DateTimeOffset GetUtcNow() => new(Now, TimeSpan.Zero);
}

/// <summary>Journal qui garde les messages formatés.</summary>
internal sealed class CapturingLogger<T>(List<string> messages) : ILogger<T>
{
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
        messages.Add(formatter(state, exception) + exception);
}

/// <summary>Envoi de SMS simulé, avec échecs programmables.</summary>
internal sealed class FakeSmsSender : ISmsSender
{
    public List<SmsMessage> Sent { get; } = [];

    public Exception? Failure { get; set; }

    public int Calls { get; private set; }

    /// <summary>Action jouée pendant l'envoi (concurrence, lenteur du fournisseur).</summary>
    public Func<CancellationToken, Task>? OnSend { get; set; }

    public async Task SendAsync(SmsMessage message, CancellationToken cancellationToken = default)
    {
        Calls++;
        if (Failure is not null)
            throw Failure;
        if (OnSend is not null)
            await OnSend(cancellationToken);
        Sent.Add(message);
    }
}

/// <summary>Contexte d'établissement et de patient courant (les dépôts simulés ne filtrent pas : la RLS est testée en intégration).</summary>
internal sealed class FakeContext : IEstablishmentContextAccessor
{
    public Guid? Patient { get; private set; }

    public IDisposable Use(Guid? establishmentId, Guid? patientId = null)
    {
        var previous = Patient;
        Patient = patientId;
        return new Restore(() => Patient = previous);
    }

    private sealed class Restore(Action action) : IDisposable
    {
        public void Dispose() => action();
    }
}

internal sealed class FakeUser(Guid? patientId) : ICurrentUser
{
    public bool IsAuthenticated => true;
    public string? Subject => "subject";
    public string? Email => null;
    public Guid? PatientId => patientId;
    public Guid? ProfessionalId => null;
    public IReadOnlySet<string> RealmRoles { get; } = new HashSet<string>();
    public IReadOnlySet<string> PlatformRoles { get; } = new HashSet<string>();
    public IReadOnlySet<string> ActiveEstablishmentRoles { get; } = new HashSet<string>();
}

/// <summary>Base en mémoire des ports de Notification.</summary>
internal sealed class Store :
    IScheduledNotificationRepository, IAppointmentScheduleRepository, IReminderSettingsRepository, IDisplayNameRepository,
    IAppNotificationRepository, INotificationPreferenceRepository, IPatientContactRepository, IUnitOfWork, IOutboxWriter
{
    public List<ScheduledNotification> Scheduled { get; } = [];
    public List<AppointmentSchedule> Schedules { get; } = [];
    public List<ReminderSettings> Settings { get; } = [];
    public List<DisplayNameProjection> Names { get; } = [];
    public List<AppNotification> Applications { get; } = [];
    public List<NotificationPreference> Preferences { get; } = [];
    public List<PatientContact> Contacts { get; } = [];
    public List<SmsLog> Logs { get; } = [];
    public List<(string RoutingKey, IntegrationEvent Event)> Outbox { get; } = [];

    public Task<ScheduledNotification?> FindAsync(Guid appointmentId, string kind, DateTime dueAt, CancellationToken cancellationToken = default) =>
        Task.FromResult(Scheduled.FirstOrDefault(s => s.AppointmentId == appointmentId && s.Kind == kind && s.DueAt == dueAt));

    public Task<ScheduledNotification?> FindOfferAsync(Guid waitlistOfferId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Scheduled.FirstOrDefault(s => s.WaitlistOfferId == waitlistOfferId));

    public Task<IReadOnlyList<ScheduledNotification>> ListScheduledAsync(Guid appointmentId, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<ScheduledNotification>>(Scheduled.Where(s => s.AppointmentId == appointmentId && s.Status == ScheduledStatus.Scheduled).ToList());

    public Task AddAsync(ScheduledNotification notification, CancellationToken cancellationToken = default)
    {
        Scheduled.Add(notification);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<ScheduledNotification>> ClaimDueAsync(DateTime now, DateTime leaseUntil, int limit, Guid? id = null, CancellationToken cancellationToken = default)
    {
        var due = Scheduled.Where(s => s.Status == ScheduledStatus.Scheduled && s.NextAttemptAt <= now && (id is null || s.Id == id)).OrderBy(s => s.DueAt).Take(limit).ToList();
        foreach (var item in due)
            item.Lease(leaseUntil);
        return Task.FromResult<IReadOnlyList<ScheduledNotification>>(due);
    }

    public Task<ScheduledNotification?> RenewLeaseAsync(Guid id, DateTime currentLease, DateTime newLease, CancellationToken cancellationToken = default)
    {
        var item = Scheduled.FirstOrDefault(s => s.Id == id && s.Status == ScheduledStatus.Scheduled && s.NextAttemptAt == currentLease);
        item?.Lease(newLease);
        return Task.FromResult(item);
    }

    Task<AppointmentSchedule?> IAppointmentScheduleRepository.GetAsync(Guid appointmentId, CancellationToken cancellationToken) =>
        Task.FromResult(Schedules.FirstOrDefault(s => s.Id == appointmentId));

    public Task AddAsync(AppointmentSchedule schedule, CancellationToken cancellationToken = default)
    {
        Schedules.Add(schedule);
        return Task.CompletedTask;
    }

    public Task<bool> ExistsAsync(Guid establishmentId, int version, CancellationToken cancellationToken = default) =>
        Task.FromResult(Settings.Any(s => s.EstablishmentId == establishmentId && s.Version == version));

    public Task AddAsync(ReminderSettings settings, CancellationToken cancellationToken = default)
    {
        Settings.Add(settings);
        return Task.CompletedTask;
    }

    public Task<ReminderSettings?> GetInForceAsync(Guid establishmentId, DateTime at, CancellationToken cancellationToken = default) =>
        Task.FromResult(Settings.Where(s => s.EstablishmentId == establishmentId && s.EffectiveFrom <= at).OrderByDescending(s => s.Version).FirstOrDefault());

    Task<DisplayNameProjection?> IDisplayNameRepository.GetAsync(Guid id, CancellationToken cancellationToken) => Task.FromResult(Names.FirstOrDefault(n => n.Id == id));

    public Task AddAsync(DisplayNameProjection projection, CancellationToken cancellationToken = default)
    {
        Names.Add(projection);
        return Task.CompletedTask;
    }

    public Task AddAsync(AppNotification notification, CancellationToken cancellationToken = default)
    {
        Applications.Add(notification);
        return Task.CompletedTask;
    }

    public Task<bool> ExistsAsync(Guid scheduledNotificationId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Applications.Any(a => a.ScheduledNotificationId == scheduledNotificationId));

    public Task<(IReadOnlyList<AppNotification> Items, int Total)> ListAsync(Guid patientId, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var mine = Applications.Where(a => a.PatientId == patientId).OrderByDescending(a => a.OccurredAt).ToList();
        return Task.FromResult(((IReadOnlyList<AppNotification>)mine.Skip((page - 1) * pageSize).Take(pageSize).ToList(), mine.Count));
    }

    public Task<int> CountUnreadAsync(Guid patientId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Applications.Count(a => a.PatientId == patientId && a.ReadAt is null));

    public Task<AppNotification?> GetAsync(Guid id, Guid patientId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Applications.FirstOrDefault(a => a.Id == id && a.PatientId == patientId));

    Task<NotificationPreference?> INotificationPreferenceRepository.GetAsync(Guid patientId, CancellationToken cancellationToken) =>
        Task.FromResult(Preferences.FirstOrDefault(p => p.PatientId == patientId));

    public Task<int> RemovePendingForRecipientAsync(Guid patientId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Scheduled.RemoveAll(s => s.RecipientPatientId == patientId && s.Status == ScheduledStatus.Scheduled));

    public Task<int> RemoveAllForPatientAsync(Guid patientId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Applications.RemoveAll(a => a.PatientId == patientId));

    public Task<int> RemoveForPatientAsync(Guid patientId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Preferences.RemoveAll(p => p.PatientId == patientId));

    public Task AddAsync(NotificationPreference preference, CancellationToken cancellationToken = default)
    {
        Preferences.Add(preference);
        return Task.CompletedTask;
    }

    Task<PatientContact?> IPatientContactRepository.GetAsync(Guid patientId, CancellationToken cancellationToken) => Task.FromResult(Contacts.FirstOrDefault(c => c.Id == patientId));

    public Task AddAsync(PatientContact contact, CancellationToken cancellationToken = default)
    {
        Contacts.Add(contact);
        return Task.CompletedTask;
    }

    public Task<bool> SmsExistsAsync(Guid sourceEventId, string template, string recipient, CancellationToken cancellationToken = default) =>
        Task.FromResult(Logs.Any(l => l.SourceEventId == sourceEventId && l.Template == template && l.Recipient == recipient));

    public Task AddSmsAsync(SmsLog log, CancellationToken cancellationToken = default)
    {
        Logs.Add(log);
        return Task.CompletedTask;
    }

    /// <summary>Nombre des prochaines écritures qui échouent (base indisponible).</summary>
    public int SaveFailures { get; set; }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        SaveFailures-- > 0 ? Task.FromException(new IOException("database unavailable")) : Task.CompletedTask;

    public Task EnqueueAsync<TEvent>(string routingKey, TEvent integrationEvent, CancellationToken cancellationToken = default)
        where TEvent : IntegrationEvent
    {
        Outbox.Add((routingKey, integrationEvent));
        return Task.CompletedTask;
    }
}

/// <summary>Banc : les gestionnaires réels sur les dépôts simulés.</summary>
internal sealed class Bench : IDisposable
{
    public const string GuardianPhone = "+2250700000010";

    /// <summary>Jeudi 7 janvier 2027, 9 h 30 à Abidjan.</summary>
    public static readonly DateTime Start = new(2027, 1, 7, 9, 30, 0, DateTimeKind.Utc);

    public Store Store { get; } = new();
    public FakeClock Clock { get; } = new(Start.AddDays(-5));
    public FakeSmsSender Sms { get; } = new();
    public FakeContext Context { get; } = new();
    public NotificationMetrics Metrics { get; } = new();
    public AppointmentNotificationOptions Options { get; } = new() { PatientWebBaseUrl = "https://patient.test" };
    public List<string> Logs { get; } = [];
    public List<(long Value, IReadOnlyDictionary<string, object?> Tags)> Measures { get; } = [];
    public NotificationDeliveryService Delivery { get; }

    public Guid Guardian { get; } = Guid.NewGuid();
    public Guid Dependent { get; } = Guid.NewGuid();
    public Guid Professional { get; } = Guid.NewGuid();
    public Guid Site { get; } = Guid.NewGuid();
    public Guid Establishment { get; } = Guid.NewGuid();
    public Guid Appointment { get; } = Guid.NewGuid();

    private readonly MeterListener _listener = new();
    private readonly ServiceProvider _services;

    public Bench()
    {
        _listener.InstrumentPublished = (instrument, listener) =>
        {
            if (ReferenceEquals(instrument.Meter, Metrics.Meter))
                listener.EnableMeasurementEvents(instrument);
        };
        _listener.SetMeasurementEventCallback<long>((_, value, tags, _) => Measures.Add((value, tags.ToArray().ToDictionary(t => t.Key, t => t.Value))));
        _listener.Start();

        var dispatcher = new SmsDispatcher(Sms, Store, Store, new CapturingLogger<SmsDispatcher>(Logs));
        _services = new ServiceCollection()
            .AddScoped(_ => new ScheduledNotificationSender(
                Store, Store, Store, Store, Store, dispatcher, Store, Store, Context, Clock, Metrics, Options, new CapturingLogger<ScheduledNotificationSender>(Logs)))
            .BuildServiceProvider();
        Delivery = new NotificationDeliveryService(
            Store, _services.GetRequiredService<IServiceScopeFactory>(), Clock, Options, new CapturingLogger<NotificationDeliveryService>(Logs));

        Store.Contacts.Add(PatientContact.Create(Guardian, GuardianPhone, Start.AddYears(-1)));
        Store.Names.Add(DisplayNameProjection.Create(Professional, DisplayNameProjection.Professional, "Dr Awa Kouassi", Start.AddYears(-1)));
        Store.Names.Add(DisplayNameProjection.Create(Site, DisplayNameProjection.Site, "Clinique Cocody", Start.AddYears(-1)));
    }

    public AppointmentBookedIntegrationEvent Booked(Guid? patient = null) => new()
    {
        AppointmentId = Appointment,
        Code = "RDV-ABC123",
        PatientId = patient ?? Dependent,
        BookedByPatientId = Guardian,
        ProfessionalId = Professional,
        SiteId = Site,
        ActId = Guid.NewGuid(),
        Start = Start,
        PaymentMode = "on_site",
        AmountXof = 10000,
        EstablishmentId = Establishment,
        OccurredOn = Clock.Now
    };

    public AppointmentCancelledV2IntegrationEvent Cancelled() => new()
    {
        AppointmentId = Appointment,
        Code = "RDV-ABC123",
        PatientId = Dependent,
        BookedByPatientId = Guardian,
        ProfessionalId = Professional,
        SiteId = Site,
        Start = Start,
        CancelledBy = "patient",
        EstablishmentId = Establishment,
        OccurredOn = Clock.Now
    };

    public AppointmentRescheduledV2IntegrationEvent Rescheduled(DateTime newStart) => new()
    {
        AppointmentId = Appointment,
        Code = "RDV-ABC123",
        PatientId = Dependent,
        BookedByPatientId = Guardian,
        ProfessionalId = Professional,
        SiteId = Site,
        OldStart = Start,
        NewStart = newStart,
        EstablishmentId = Establishment,
        OccurredOn = Clock.Now
    };

    public Task BookAsync(AppointmentBookedIntegrationEvent? @event = null) =>
        new AppointmentBookedIntegrationEventHandler(Store, Store, Store, Context, Delivery, Store, Clock, Options).HandleAsync(@event ?? Booked());

    public Task CancelAsync(AppointmentCancelledV2IntegrationEvent? @event = null) =>
        new AppointmentCancelledIntegrationEventHandler(Store, Store, Delivery, Store).HandleAsync(@event ?? Cancelled());

    public Task RescheduleAsync(AppointmentRescheduledV2IntegrationEvent @event) =>
        new AppointmentRescheduledIntegrationEventHandler(Store, Store, Delivery, Store, Clock, Options).HandleAsync(@event);

    /// <summary>Avance l'horloge et fait passer la tâche périodique.</summary>
    public Task<int> RunAtAsync(DateTime now)
    {
        Clock.Now = now;
        return Delivery.RunDueAsync();
    }

    public List<ScheduledNotification> Reminders(string status = ScheduledStatus.Scheduled) =>
        Store.Scheduled.Where(s => s.Kind == NotificationKinds.Reminder && s.Status == status).OrderBy(s => s.DueAt).ToList();

    public void Dispose()
    {
        _services.Dispose();
        _listener.Dispose();
        Metrics.Dispose();
    }
}
