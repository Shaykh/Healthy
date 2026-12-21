using Healthy.Compliance.Domain.Entities;
using Healthy.Shared.Infrastructure.Guardianships;
using Healthy.Shared.Infrastructure.Messaging;
using Healthy.Shared.Infrastructure.Outbox;
using Healthy.Shared.Infrastructure.Persistence.Interceptors;
using Microsoft.EntityFrameworkCore;

namespace Healthy.Compliance.Infrastructure.Persistence;

/// <summary>
/// Contexte EF Core de la base <c>HealthyCompliance</c>. Porte l'outbox (<see cref="IHasOutbox"/>) et le store d'idempotence des consommateurs
/// (<see cref="IProcessedMessageStoreDbContext"/>). Les tables <c>verification_documents</c> et <c>admin_audit_log</c> ne sont pas multi-établissements
/// (le dossier est désigné par <c>subject_id</c> et contrôlé par <c>IAccessGuard</c>) : ni filtre global, ni RLS d'établissement. <c>consents</c> est transverse au patient
/// (RLS par <c>app.patient_id</c>, itération 13) ; <c>guardianships</c> est la projection des délégations (D5). <c>coverage_catalog_versions</c> (catalogue CMU, itération 14) : données publiques en ajout seul, sans RLS.
/// </summary>
public sealed class ComplianceDbContext(DbContextOptions<ComplianceDbContext> options) : DbContext(options), IHasOutbox, IProcessedMessageStoreDbContext, IGuardianshipsDbContext
{
    private readonly AuditableEntityInterceptor _auditableEntityInterceptor = new();

    public DbSet<VerificationDocument> VerificationDocuments { get; set; } = null!;
    public DbSet<AdminAuditEntry> AdminAuditLog { get; set; } = null!;
    public DbSet<Consent> Consents { get; set; } = null!;
    public DbSet<CoverageCatalogVersion> CoverageCatalogVersions { get; set; } = null!;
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
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ComplianceDbContext).Assembly);
        modelBuilder.ConfigureGuardianships();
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
