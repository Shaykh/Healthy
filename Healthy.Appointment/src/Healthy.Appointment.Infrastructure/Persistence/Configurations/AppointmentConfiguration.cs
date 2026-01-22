using Healthy.Appointment.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using AppointmentAggregate = Healthy.Appointment.Domain.Aggregates.Appointment;

namespace Healthy.Appointment.Infrastructure.Persistence.Configurations;

/// <summary>
/// Entity Framework Core configuration for the Appointment aggregate.
/// </summary>
internal sealed class AppointmentConfiguration : IEntityTypeConfiguration<AppointmentAggregate>
{
    public void Configure(EntityTypeBuilder<AppointmentAggregate> builder)
    {
        builder.ToTable("Appointments");

        // Configure primary key
        builder.HasKey(a => a.Id);

        // Configure value objects as owned entities
        builder.OwnsOne(a => a.PatientId, patientId =>
        {
            patientId.Property(p => p.Value)
                .HasColumnName("PatientId")
                .IsRequired();
        });

        builder.OwnsOne(a => a.StaffId, staffId =>
        {
            staffId.Property(s => s.Value)
                .HasColumnName("StaffId")
                .IsRequired();
        });

        builder.OwnsOne(a => a.AppointmentTime, appointmentTime =>
        {
            appointmentTime.Property(at => at.StartTime)
                .HasColumnName("StartTime")
                .IsRequired();

            appointmentTime.Property(at => at.EndTime)
                .HasColumnName("EndTime")
                .IsRequired();
        });

        // Configure code
        builder.Property(a => a.Code)
            .HasColumnName("Code")
            .HasMaxLength(50)
            .IsRequired();

        // Configure status as a string
        builder.Property(a => a.Status)
            .HasConversion(
                status => status.Value,
                value => AppointmentStatus.FromString(value).Value)
            .HasColumnName("Status")
            .HasMaxLength(50)
            .IsRequired();

        // Configure simple properties
        builder.Property(a => a.Notes)
            .HasColumnName("Notes")
            .HasMaxLength(1000)
            .IsRequired(false);

        builder.Property(a => a.CancellationReason)
            .HasColumnName("CancellationReason")
            .HasMaxLength(500)
            .IsRequired(false);

        // Configure audit properties (from Entity base class)
        builder.Property(a => a.CreatedAt)
            .HasColumnName("CreatedAt")
            .IsRequired();

        builder.Property(a => a.CreatedBy)
            .HasColumnName("CreatedBy")
            .HasMaxLength(255)
            .IsRequired(false);

        builder.Property(a => a.UpdatedAt)
            .HasColumnName("UpdatedAt")
            .IsRequired();

        builder.Property(a => a.UpdatedBy)
            .HasColumnName("UpdatedBy")
            .HasMaxLength(255)
            .IsRequired(false);

        // Configure soft delete property (from Entity base class)
        builder.Property(a => a.DeletedAt)
            .HasColumnName("DeletedAt")
            .IsRequired(false);

        // Configure global query filter to exclude soft-deleted entities
        // Entities with DeletedAt != null are considered deleted
        builder.HasQueryFilter(a => a.DeletedAt == null);

        // Configure indexes for performance
        builder.HasIndex(a => a.Code)
            .IsUnique()
            .HasDatabaseName("IX_Appointments_Code");

        builder.HasIndex(a => a.PatientId.Value)
            .HasDatabaseName("IX_Appointments_PatientId");

        builder.HasIndex(a => a.StaffId.Value)
            .HasDatabaseName("IX_Appointments_StaffId");

        builder.HasIndex(a => a.AppointmentTime.StartTime)
            .HasDatabaseName("IX_Appointments_StartTime");

        // Composite index for date range queries
        builder.HasIndex(a => new { a.AppointmentTime.StartTime, a.AppointmentTime.EndTime })
            .HasDatabaseName("IX_Appointments_DateRange");
    }
}
