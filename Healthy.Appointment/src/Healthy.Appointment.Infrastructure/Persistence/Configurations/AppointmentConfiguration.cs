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

            // Configure index on owned entity property
            patientId.HasIndex(p => p.Value)
                .HasDatabaseName("IX_Appointments_PatientId");
        });

        builder.OwnsOne(a => a.StaffId, staffId =>
        {
            staffId.Property(s => s.Value)
                .HasColumnName("StaffId")
                .IsRequired();

            // Configure index on owned entity property
            staffId.HasIndex(s => s.Value)
                .HasDatabaseName("IX_Appointments_StaffId");
        });

        builder.OwnsOne(a => a.AppointmentTime, appointmentTime =>
        {
            appointmentTime.Property(at => at.StartTime)
                .HasColumnName("StartTime")
                .IsRequired();

            appointmentTime.Property(at => at.EndTime)
                .HasColumnName("EndTime")
                .IsRequired();

            // Configure index on owned entity property
            appointmentTime.HasIndex(at => at.StartTime)
                .HasDatabaseName("IX_Appointments_StartTime");

            // Configure composite index for date range queries
            appointmentTime.HasIndex(at => new { at.StartTime, at.EndTime })
                .HasDatabaseName("IX_Appointments_DateRange");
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

        // Note: Indexes on owned entity properties are configured within the OwnsOne configuration above
    }
}
