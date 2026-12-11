using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Infrastructure.Establishments;
using Healthy.Shared.Infrastructure.Messaging;
using Healthy.Shared.Infrastructure.Outbox;
using Healthy.Shared.Infrastructure.Persistence.Interceptors;
using Healthy.Staff.Domain;
using Microsoft.EntityFrameworkCore;
using StaffAggregate = Healthy.Staff.Domain.Aggregates.Staff;

namespace Healthy.Staff.Infrastructure.Persistence;

/// <summary>
/// Contexte de base de données Entity Framework Core du personnel.
/// Implémente <c>IHasOutbox</c> pour l'outbox transactionnelle (même transaction de base de données que les données métier), <c>IProcessedMessageStoreDbContext</c>
/// pour l'idempotence des consommateurs et <c>IEstablishmentFilterSource</c> pour les entités multi-établissements (appartenances, actes).
/// </summary>
/// <remarks>
/// Le filtre d'établissement est lu en direct (<see cref="CurrentEstablishmentId"/>) : les consommateurs et les handlers changent d'établissement par
/// <c>IEstablishmentContextAccessor.Use</c> après la création du contexte. Les professionnels, liens, justificatifs et référentiels sont transverses.
/// </remarks>
public sealed class StaffDbContext : DbContext, IHasOutbox, IProcessedMessageStoreDbContext, IEstablishmentFilterSource
{
    private readonly IEstablishmentContext? _establishmentContext;
    private readonly AuditableEntityInterceptor _auditableEntityInterceptor = new();

    /// <summary>Constructeur sans contexte d'établissement (outils de migration, tests).</summary>
    public StaffDbContext(DbContextOptions<StaffDbContext> options) : base(options)
    {
    }

    /// <summary>Constructeur de l'injection de dépendances.</summary>
    public StaffDbContext(DbContextOptions<StaffDbContext> options, IEstablishmentContext establishmentContext) : base(options)
    {
        _establishmentContext = establishmentContext;
    }

    /// <inheritdoc />
    public Guid? CurrentEstablishmentId => _establishmentContext?.EstablishmentId;

    /// <inheritdoc />
    public Guid? CurrentPatientId => _establishmentContext?.PatientId;

    public DbSet<Professional> Professionals { get; set; } = null!;
    public DbSet<Membership> Memberships { get; set; } = null!;
    public DbSet<MembershipLink> MembershipLinks { get; set; } = null!;
    public DbSet<Act> Acts { get; set; } = null!;
    public DbSet<ProfessionalDocument> ProfessionalDocuments { get; set; } = null!;
    public DbSet<ReferentialProjection> ReferentialProjections { get; set; } = null!;
    public DbSet<ProcessedIntegrationMessage> ProcessedIntegrationMessages { get; set; } = null!;

    public DbSet<StaffAggregate> Staff { get; set; } = null!;
    public DbSet<OutboxMessage> OutboxMessages { get; set; } = null!;

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        optionsBuilder.AddInterceptors(_auditableEntityInterceptor);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Ignore<StaffScheduleEntry>();
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(StaffDbContext).Assembly);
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
