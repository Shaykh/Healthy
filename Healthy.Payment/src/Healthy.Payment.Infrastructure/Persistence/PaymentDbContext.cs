using Healthy.Payment.Domain;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Infrastructure.Establishments;
using Healthy.Shared.Infrastructure.Guardianships;
using Healthy.Shared.Infrastructure.Messaging;
using Healthy.Shared.Infrastructure.Outbox;
using Microsoft.EntityFrameworkCore;

namespace Healthy.Payment.Infrastructure.Persistence;

/// <summary>
/// Contexte EF Core de la base <c>HealthyPayment</c>, sous le rôle <c>healthy_app</c>. Transactions, journal, remboursements et rendez-vous à payer sont sous double RLS
/// (établissement, ou patient et personnes à charge) ; <c>guardianships</c> est hors RLS.
/// </summary>
public sealed class PaymentDbContext : DbContext, IHasOutbox, IProcessedMessageStoreDbContext, IEstablishmentFilterSource, IGuardianshipsDbContext
{
    private readonly IEstablishmentContext? _establishmentContext;

    public PaymentDbContext(DbContextOptions<PaymentDbContext> options) : base(options)
    {
    }

    public PaymentDbContext(DbContextOptions<PaymentDbContext> options, IEstablishmentContext establishmentContext) : base(options)
    {
        _establishmentContext = establishmentContext;
    }

    public Guid? CurrentEstablishmentId => _establishmentContext?.EstablishmentId;

    public Guid? CurrentPatientId => _establishmentContext?.PatientId;

    public DbSet<PaymentTransaction> PaymentTransactions { get; set; } = null!;
    public DbSet<PaymentEvent> PaymentEvents { get; set; } = null!;
    public DbSet<Refund> Refunds { get; set; } = null!;
    public DbSet<PayableAppointment> PayableAppointments { get; set; } = null!;
    public DbSet<GuardianshipEntry> Guardianships { get; set; } = null!;
    public DbSet<OutboxMessage> OutboxMessages { get; set; } = null!;
    public DbSet<ProcessedIntegrationMessage> ProcessedIntegrationMessages { get; set; } = null!;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(PaymentDbContext).Assembly);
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
