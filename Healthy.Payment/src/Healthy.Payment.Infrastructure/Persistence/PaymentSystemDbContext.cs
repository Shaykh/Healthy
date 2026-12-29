using Microsoft.EntityFrameworkCore;

namespace Healthy.Payment.Infrastructure.Persistence;

/// <summary>Ligne de la vue <c>platform_payments</c> : ni nom, ni page de paiement, ni patient ayant réservé.</summary>
public sealed class PlatformPaymentRow
{
    public Guid Id { get; init; }
    public Guid AppointmentId { get; init; }
    public string AppointmentCode { get; init; } = string.Empty;
    public Guid EstablishmentId { get; init; }
    public Guid PatientId { get; init; }
    public int AmountXof { get; init; }
    public string Channel { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public string? FailureReason { get; init; }
    public string? PayerPhoneMasked { get; init; }
    public string Provider { get; init; } = string.Empty;
    public string? ProviderReference { get; init; }
    public int ProviderFeeXof { get; init; }
    public int PlatformCommissionXof { get; init; }
    public int RefundedAmountXof { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime? CompletedAt { get; init; }
    public DateTime? UnappliedAt { get; init; }
    public DateTime? AppliedAt { get; init; }
}

/// <summary>Ligne de la vue <c>platform_refunds</c> : sans le motif saisi.</summary>
public sealed class PlatformRefundRow
{
    public Guid Id { get; init; }
    public Guid PaymentId { get; init; }
    public int AmountXof { get; init; }
    public string Status { get; init; } = string.Empty;
    public string Cause { get; init; } = string.Empty;
    public DateTime CreatedAt { get; init; }
    public DateTime? CompletedAt { get; init; }
}

/// <summary>Ligne de la vue <c>platform_payment_events</c>.</summary>
public sealed class PlatformPaymentEventRow
{
    public Guid PaymentId { get; init; }
    public string Kind { get; init; } = string.Empty;
    public string? FromStatus { get; init; }
    public string ToStatus { get; init; } = string.Empty;
    public string Source { get; init; } = string.Empty;
    public DateTime OccurredAt { get; init; }
}

/// <summary>
/// Contexte de supervision (D15), sous le rôle <c>healthy_payment_system</c> (chaîne <c>ConnectionStrings:PaymentSystem</c>) : lecture seule de trois vues. Aucun intercepteur de RLS.
/// </summary>
public sealed class PaymentSystemDbContext(DbContextOptions<PaymentSystemDbContext> options) : DbContext(options)
{
    public DbSet<PlatformPaymentRow> Payments { get; set; } = null!;

    public DbSet<PlatformRefundRow> Refunds { get; set; } = null!;

    public DbSet<PlatformPaymentEventRow> Events { get; set; } = null!;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<PlatformPaymentRow>(e => e.HasNoKey().ToView("platform_payments"));
        modelBuilder.Entity<PlatformRefundRow>(e => e.HasNoKey().ToView("platform_refunds"));
        modelBuilder.Entity<PlatformPaymentEventRow>(e => e.HasNoKey().ToView("platform_payment_events"));
    }
}
