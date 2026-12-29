using Healthy.Payment.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Healthy.Payment.Infrastructure.Persistence.Configurations;

/// <summary>Index partiels de D8 et de l'arbitrage 4 ; leurs noms sont lus par les tests.</summary>
internal static class PaymentIndexes
{
    public const string OpenPayment = "IX_PaymentTransactions_OneOpenPerAppointment";

    public const string SucceededPayment = "IX_PaymentTransactions_OneSucceededPerAppointment";

    public const string AutomaticRefund = "IX_Refunds_OneAutomaticPerPayment";
}

public sealed class PaymentTransactionConfiguration : IEntityTypeConfiguration<PaymentTransaction>
{
    public void Configure(EntityTypeBuilder<PaymentTransaction> builder)
    {
        builder.ToTable("PaymentTransactions");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.AppointmentCode).HasMaxLength(32).IsRequired();
        builder.Property(x => x.Channel).HasConversion(v => v.ToWire(), v => Wire.ParseChannel(v)).HasMaxLength(16);
        builder.Property(x => x.Status).HasConversion(v => v.ToWire(), v => Wire.ParseStatus(v)).HasMaxLength(16);
        builder.Property(x => x.FailureReason)
            .HasConversion(v => v!.Value.ToWire(), v => Wire.ParseReason(v)).HasMaxLength(32);
        builder.Property(x => x.PayerPhoneMasked).HasMaxLength(32);
        builder.Property(x => x.Provider).HasMaxLength(32).IsRequired();
        builder.Property(x => x.ProviderReference).HasMaxLength(200);
        builder.Property(x => x.RedirectUrl).HasMaxLength(500);
        builder.HasMany(x => x.Events).WithOne().HasForeignKey(x => x.PaymentId).OnDelete(DeleteBehavior.Restrict);
        builder.Navigation(x => x.Events).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.HasIndex(x => x.AppointmentId, PaymentIndexes.OpenPayment).IsUnique().HasFilter("\"Status\" IN ('initiated', 'pending')");
        builder.HasIndex(x => x.AppointmentId, PaymentIndexes.SucceededPayment).IsUnique().HasFilter("\"Status\" IN ('succeeded', 'refunded')");
        builder.HasIndex(x => x.ProviderReference).IsUnique();
        builder.HasIndex(x => x.NextCheckAt);
        builder.HasIndex(x => new { x.EstablishmentId, x.CreatedAt });
        builder.HasIndex(x => new { x.PatientId, x.CreatedAt });
    }
}

public sealed class PaymentEventConfiguration : IEntityTypeConfiguration<PaymentEvent>
{
    public void Configure(EntityTypeBuilder<PaymentEvent> builder)
    {
        builder.ToTable("PaymentEvents");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.Kind).HasConversion(v => v.ToWire(), v => Wire.ParseKind(v)).HasMaxLength(16);
        builder.Property(x => x.FromStatus).HasConversion(v => v!.Value.ToWire(), v => Wire.ParseStatus(v)).HasMaxLength(16);
        builder.Property(x => x.ToStatus).HasConversion(v => v.ToWire(), v => Wire.ParseStatus(v)).HasMaxLength(16);
        builder.Property(x => x.Source).HasConversion(v => v.ToWire(), v => Wire.ParseSource(v)).HasMaxLength(16);
        builder.Property(x => x.NotificationHash).HasMaxLength(64);
        builder.HasIndex(x => new { x.PaymentId, x.OccurredAt });
    }
}

public sealed class RefundConfiguration : IEntityTypeConfiguration<Refund>
{
    public void Configure(EntityTypeBuilder<Refund> builder)
    {
        builder.ToTable("Refunds");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.Status).HasConversion(v => v.ToWire(), v => Wire.ParseRefundStatus(v)).HasMaxLength(16);
        builder.Property(x => x.Cause).HasConversion(v => v.ToWire(), v => Wire.ParseCause(v)).HasMaxLength(32);
        builder.Property(x => x.Reason).HasMaxLength(Refund.MaxReasonLength);
        builder.Property(x => x.ProviderReference).HasMaxLength(200);
        builder.HasOne<PaymentTransaction>().WithMany().HasForeignKey(x => x.PaymentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(x => x.PaymentId);
        builder.HasIndex(x => x.PaymentId, PaymentIndexes.AutomaticRefund).IsUnique().HasFilter("\"Cause\" <> 'manual'");
        builder.HasIndex(x => x.NextAttemptAt);
    }
}

public sealed class PayableAppointmentConfiguration : IEntityTypeConfiguration<PayableAppointment>
{
    public void Configure(EntityTypeBuilder<PayableAppointment> builder)
    {
        builder.ToTable("PayableAppointments");
        builder.HasKey(x => x.AppointmentId);
        builder.Property(x => x.AppointmentId).ValueGeneratedNever();
        builder.Property(x => x.Code).HasMaxLength(32).IsRequired();
        builder.HasIndex(x => x.PatientId);
    }
}
