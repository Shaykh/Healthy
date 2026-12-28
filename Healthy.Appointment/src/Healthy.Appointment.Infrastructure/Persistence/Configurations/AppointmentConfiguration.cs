using Healthy.Appointment.Domain.Booking;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using AppointmentAggregate = Healthy.Appointment.Domain.Aggregates.Appointment;

namespace Healthy.Appointment.Infrastructure.Persistence.Configurations;

/// <summary>Table <c>Appointments</c> (itération 16, D1) : double RLS (établissement et patient, avec ses personnes à charge). Le motif d'annulation est un texte libre de 500 caractères au plus (V11).</summary>
internal sealed class AppointmentConfiguration : IEntityTypeConfiguration<AppointmentAggregate>
{
    public void Configure(EntityTypeBuilder<AppointmentAggregate> builder)
    {
        builder.ToTable("Appointments");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Code).HasMaxLength(16).IsRequired();
        builder.Property(a => a.Status)
            .HasConversion(status => status.ToWire(), wire => AppointmentStatusRules.Parse(wire))
            .HasMaxLength(32)
            .IsRequired();
        builder.Property(a => a.PaymentMode).HasMaxLength(16).IsRequired();
        builder.Property(a => a.Kind).HasMaxLength(24).IsRequired();
        builder.Property(a => a.ActLabel).HasMaxLength(200).IsRequired();
        builder.Property(a => a.ProfessionalDisplayName).HasMaxLength(300).IsRequired();
        builder.Property(a => a.SiteName).HasMaxLength(200).IsRequired();
        builder.Property(a => a.CancelledBy).HasMaxLength(16);
        builder.Property(a => a.CancellationReason).HasMaxLength(AppointmentAggregate.MaxReasonLength);
        builder.Property(a => a.Start).HasColumnType("timestamp with time zone");
        builder.Property(a => a.End).HasColumnType("timestamp with time zone");
        builder.Property(a => a.CancellableFreeUntil).HasColumnType("timestamp with time zone");
        builder.Property(a => a.CreatedBy).HasMaxLength(255);
        builder.Property(a => a.UpdatedBy).HasMaxLength(255);
        // Jeton de concurrence sur la colonne système xmin (REV-16-007) : une annulation ou un déplacement parti d'une lecture périmée échoue.
        builder.Property<uint>("Version").IsRowVersion();
        builder.Property(a => a.OnlineAmountKind).HasMaxLength(16);
        builder.Property(a => a.HoldExpiresAt).HasColumnType("timestamp with time zone");
        builder.Property(a => a.UnappliedPaymentIds).HasDefaultValueSql("'{}'::uuid[]");
        builder.Ignore(a => a.IsActive);
        builder.HasIndex(a => a.HoldExpiresAt).HasFilter("\"Status\" = 'pending_payment'").HasDatabaseName("IX_Appointments_PendingHold");
        builder.HasIndex(a => a.Code).IsUnique().HasDatabaseName("IX_Appointments_Code");
        builder.HasIndex(a => new { a.PatientId, a.Start });
        builder.HasIndex(a => new { a.EstablishmentId, a.ProfessionalId, a.Start });
    }
}
