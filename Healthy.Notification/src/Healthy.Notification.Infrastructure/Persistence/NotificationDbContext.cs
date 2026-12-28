using Healthy.Notification.Domain.Entities;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Infrastructure.Establishments;
using Healthy.Shared.Infrastructure.Messaging;
using Healthy.Shared.Infrastructure.Outbox;
using Healthy.Shared.Infrastructure.Persistence.Interceptors;
using Microsoft.EntityFrameworkCore;
using NotificationEntity = Healthy.Notification.Domain.Entities.Notification;

namespace Healthy.Notification.Infrastructure.Persistence;

/// <summary>
/// Contexte EF Core de la base des notifications.
/// Implémente <see cref="IProcessedMessageStoreDbContext"/> pour l'idempotence durable du consommateur.
/// </summary>
/// <remarks>
/// <b>Filtre d'établissement lu en direct</b> (comme Directory) : <see cref="CurrentEstablishmentId"/> relit le contexte à chaque requête, car les consommateurs
/// changent d'établissement par <c>IEstablishmentContextAccessor.Use</c> après la création du contexte (scoped). <c>EstablishmentAdmins</c> et <c>ReminderSettings</c> sont sous RLS d'établissement, <c>AppNotifications</c> et <c>NotificationPreferences</c> sous RLS patient ;
/// <c>Notifications</c>, <c>ProfessionalContacts</c> (transverse : un professionnel n'appartient pas à un établissement), <c>EmailDeliveries</c>, <c>PatientContacts</c> et <c>SmsLogs</c> (transverses : un patient n'appartient pas à un établissement) ne le sont pas.
/// </remarks>
public sealed class NotificationDbContext : DbContext, IProcessedMessageStoreDbContext, IEstablishmentFilterSource, IHasOutbox
{
    private readonly IEstablishmentContext? _establishmentContext;
    private readonly AuditableEntityInterceptor _auditableEntityInterceptor = new();

    /// <summary>Constructeur sans contexte d'établissement (outils de migration, tests) : aucune ligne d'établissement n'est visible par le filtre global.</summary>
    public NotificationDbContext(DbContextOptions<NotificationDbContext> options) : base(options)
    {
    }

    /// <summary>Constructeur de l'injection de dépendances.</summary>
    public NotificationDbContext(DbContextOptions<NotificationDbContext> options, IEstablishmentContext establishmentContext) : base(options)
    {
        _establishmentContext = establishmentContext;
    }

    /// <inheritdoc />
    public Guid? CurrentEstablishmentId => _establishmentContext?.EstablishmentId;

    /// <inheritdoc />
    public Guid? CurrentPatientId => _establishmentContext?.PatientId;

    public DbSet<NotificationEntity> Notifications { get; set; } = null!;
    public DbSet<ProfessionalContact> ProfessionalContacts { get; set; } = null!;
    public DbSet<EstablishmentAdmin> EstablishmentAdmins { get; set; } = null!;
    public DbSet<EmailDelivery> EmailDeliveries { get; set; } = null!;
    public DbSet<PatientContact> PatientContacts { get; set; } = null!;
    public DbSet<SmsLog> SmsLogs { get; set; } = null!;
    public DbSet<ScheduledNotification> ScheduledNotifications { get; set; } = null!;
    public DbSet<AppNotification> AppNotifications { get; set; } = null!;
    public DbSet<NotificationPreference> NotificationPreferences { get; set; } = null!;
    public DbSet<AppointmentSchedule> AppointmentSchedules { get; set; } = null!;
    public DbSet<ReminderSettings> ReminderSettings { get; set; } = null!;
    public DbSet<DisplayNameProjection> DisplayNames { get; set; } = null!;
    public DbSet<OutboxMessage> OutboxMessages { get; set; } = null!;
    public DbSet<ProcessedIntegrationMessage> ProcessedIntegrationMessages { get; set; } = null!;

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        optionsBuilder.AddInterceptors(_auditableEntityInterceptor);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(NotificationDbContext).Assembly);
        modelBuilder.ApplyEstablishmentQueryFilters(this);
        modelBuilder.Entity<ProcessedIntegrationMessage>(e =>
        {
            e.ToTable("ProcessedIntegrationMessages");
            e.HasKey(x => x.MessageId);
            e.Property(x => x.MessageId).HasMaxLength(512);
            e.Property(x => x.ExpiresAtUtc).IsRequired();
        });
        modelBuilder.Entity<OutboxMessage>(e =>
        {
            e.ToTable("OutboxMessages");
            e.HasKey(x => x.Id);
            e.Property(x => x.Exchange).IsRequired().HasMaxLength(256);
            e.Property(x => x.RoutingKey).IsRequired().HasMaxLength(256);
            e.Property(x => x.EventTypeName).IsRequired().HasMaxLength(512);
            e.Property(x => x.PayloadJson).IsRequired();
            e.Property(x => x.CreatedAtUtc).IsRequired();
            e.Property(x => x.AttemptCount).IsRequired();
            e.Property(x => x.Error).HasMaxLength(2000);
            e.HasIndex(x => new { x.ProcessedAtUtc, x.LockedUntilUtc, x.CreatedAtUtc });
        });
    }
}
