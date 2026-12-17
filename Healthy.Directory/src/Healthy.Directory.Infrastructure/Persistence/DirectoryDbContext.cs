using Healthy.Directory.Domain;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Infrastructure.Establishments;
using Healthy.Shared.Infrastructure.Messaging;
using Healthy.Shared.Infrastructure.Outbox;
using Healthy.Shared.Infrastructure.Persistence.Interceptors;
using Microsoft.EntityFrameworkCore;

namespace Healthy.Directory.Infrastructure.Persistence;

/// <summary>
/// Contexte EF Core de la base <c>HealthyDirectory</c> (sous le rôle <c>healthy_app</c>, soumis à la RLS). Porte l'outbox (<see cref="IHasOutbox"/>) et le store
/// d'idempotence des consommateurs (<see cref="IProcessedMessageStoreDbContext"/>).
/// </summary>
/// <remarks>
/// <b>Filtre d'établissement lu en direct</b> : <see cref="CurrentEstablishmentId"/> lit le contexte d'établissement à chaque requête, et non à la construction,
/// car les handlers d'administration (D3) et les consommateurs changent d'établissement par <c>IEstablishmentContextAccessor.Use</c> après la création du
/// contexte (scoped). Le filtre global et la RLS restent alignés : l'intercepteur de connexion relit le même contexte à chaque ouverture.
/// L'établissement n'a pas de colonne <c>EstablishmentId</c> : c'est lui-même l'établissement (filtre sur <c>Id</c>, RLS sur la colonne <c>Id</c>).
/// Les référentiels et <c>ProfessionalStates</c> sont transverses (ni filtre ni RLS). Les projections publiques de la recherche (<c>SearchEntries</c>, <c>PractitionerProfiles</c>, <c>PublicActs</c>, <c>PractitionerAvailabilities</c>, <c>CoverageCatalogStates</c>, itération 14, D3) le sont aussi : exception figée par <c>PublicTablesArchitectureTests</c>.
/// </remarks>
public sealed class DirectoryDbContext : DbContext, IHasOutbox, IProcessedMessageStoreDbContext, IEstablishmentFilterSource
{
    private readonly IEstablishmentContext? _establishmentContext;
    private readonly AuditableEntityInterceptor _auditableEntityInterceptor = new();

    /// <summary>Constructeur sans contexte d'établissement (outils de migration, tests) : aucune ligne n'est visible par le filtre global.</summary>
    public DirectoryDbContext(DbContextOptions<DirectoryDbContext> options) : base(options)
    {
    }

    /// <summary>Constructeur de l'injection de dépendances.</summary>
    public DirectoryDbContext(DbContextOptions<DirectoryDbContext> options, IEstablishmentContext establishmentContext) : base(options)
    {
        _establishmentContext = establishmentContext;
    }

    /// <inheritdoc />
    public Guid? CurrentEstablishmentId => _establishmentContext?.EstablishmentId;

    /// <inheritdoc />
    public Guid? CurrentPatientId => _establishmentContext?.PatientId;

    public DbSet<Establishment> Establishments { get; set; } = null!;
    public DbSet<Site> Sites { get; set; } = null!;
    public DbSet<EstablishmentSettings> EstablishmentSettings { get; set; } = null!;
    public DbSet<EstablishmentDocument> EstablishmentDocuments { get; set; } = null!;
    public DbSet<EstablishmentPractitioner> EstablishmentPractitioners { get; set; } = null!;
    public DbSet<ProfessionalState> ProfessionalStates { get; set; } = null!;
    public DbSet<ReferentialEntry> ReferentialEntries { get; set; } = null!;
    public DbSet<SearchEntry> SearchEntries { get; set; } = null!;
    public DbSet<PractitionerProfile> PractitionerProfiles { get; set; } = null!;
    public DbSet<PublicAct> PublicActs { get; set; } = null!;
    public DbSet<PractitionerAvailability> PractitionerAvailabilities { get; set; } = null!;
    public DbSet<CoverageCatalogState> CoverageCatalogStates { get; set; } = null!;
    public DbSet<OutboxMessage> OutboxMessages { get; set; } = null!;
    public DbSet<ProcessedIntegrationMessage> ProcessedIntegrationMessages { get; set; } = null!;

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        optionsBuilder.AddInterceptors(_auditableEntityInterceptor);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasPostgresExtension("postgis");
        modelBuilder.HasPostgresExtension("unaccent");
        modelBuilder.HasPostgresExtension("pg_trgm");
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(DirectoryDbContext).Assembly);
        modelBuilder.ApplyEstablishmentQueryFilters(this);
        modelBuilder.Entity<Establishment>().HasQueryFilter(e => e.Id == CurrentEstablishmentId);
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
