using Healthy.Appointment.Domain.Agenda;
using Healthy.Appointment.Domain.Booking;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Infrastructure.Establishments;
using Healthy.Shared.Infrastructure.Guardianships;
using Healthy.Shared.Infrastructure.Messaging;
using Healthy.Shared.Infrastructure.Outbox;
using Healthy.Shared.Infrastructure.Persistence.Interceptors;
using Microsoft.EntityFrameworkCore;
using AppointmentAggregate = Healthy.Appointment.Domain.Aggregates.Appointment;

namespace Healthy.Appointment.Infrastructure.Persistence;

/// <summary>
/// Contexte EF Core de la base des rendez-vous (sous le rôle <c>healthy_app</c>, soumis à la RLS pour les tables de l'agenda, itération 15).
/// Implémente <c>IHasOutbox</c> pour l'outbox transactionnelle (même transaction de base de données que les données métier) et
/// <see cref="IProcessedMessageStoreDbContext"/> pour l'idempotence des consommateurs.
/// </summary>
/// <remarks>
/// <b>Filtre d'établissement lu en direct</b> : <see cref="CurrentEstablishmentId"/> lit le contexte d'établissement à chaque requête (les consommateurs et la route
/// publique des créneaux changent d'établissement par <c>IEstablishmentContextAccessor.Use</c> après la création du contexte). <c>Appointments</c> est sous double portée
/// (établissement ou patient et personnes à charge, D6). <see cref="ProfessionalState"/> est transverse (exception figée par un test d'architecture).
/// </remarks>
public sealed class AppointmentDbContext : DbContext, IHasOutbox, IProcessedMessageStoreDbContext, IEstablishmentFilterSource, IGuardianshipsDbContext
{
    private readonly IEstablishmentContext? _establishmentContext;
    private readonly AuditableEntityInterceptor _auditableEntityInterceptor = new();

    /// <summary>Constructeur sans contexte d'établissement (outils de migration, tests) : aucune ligne d'établissement n'est visible par le filtre global.</summary>
    public AppointmentDbContext(DbContextOptions<AppointmentDbContext> options) : base(options)
    {
    }

    /// <summary>Constructeur de l'injection de dépendances.</summary>
    public AppointmentDbContext(DbContextOptions<AppointmentDbContext> options, IEstablishmentContext establishmentContext) : base(options)
    {
        _establishmentContext = establishmentContext;
    }

    /// <inheritdoc />
    public Guid? CurrentEstablishmentId => _establishmentContext?.EstablishmentId;

    /// <inheritdoc />
    public Guid? CurrentPatientId => _establishmentContext?.PatientId;

    public DbSet<AppointmentAggregate> Appointments { get; set; } = null!;
    public DbSet<AvailabilityRule> AvailabilityRules { get; set; } = null!;
    public DbSet<OccupiedSlot> Slots { get; set; } = null!;
    public DbSet<AgendaAct> Acts { get; set; } = null!;
    public DbSet<AgendaPractitioner> EstablishmentPractitioners { get; set; } = null!;
    public DbSet<ProfessionalState> ProfessionalStates { get; set; } = null!;
    public DbSet<BookingSettings> BookingSettings { get; set; } = null!;
    public DbSet<AgendaSite> Sites { get; set; } = null!;
    public DbSet<NextAvailability> NextAvailabilities { get; set; } = null!;
    public DbSet<ListingEntry> Listings { get; set; } = null!;
    public DbSet<BookingConsent> BookingConsents { get; set; } = null!;
    public DbSet<BookingProfile> BookingProfiles { get; set; } = null!;
    public DbSet<WaitlistEntry> WaitlistEntries { get; set; } = null!;
    public DbSet<WaitlistOffer> WaitlistOffers { get; set; } = null!;
    public DbSet<GuardianshipEntry> Guardianships { get; set; } = null!;
    public DbSet<OutboxMessage> OutboxMessages { get; set; } = null!;
    public DbSet<ProcessedIntegrationMessage> ProcessedIntegrationMessages { get; set; } = null!;

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        optionsBuilder.AddInterceptors(_auditableEntityInterceptor);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasPostgresExtension("btree_gist");
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppointmentDbContext).Assembly);
        modelBuilder.ConfigureGuardianships();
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
