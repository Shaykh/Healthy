using System.Text.Json;
using Healthy.Staff.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StaffAggregate = Healthy.Staff.Domain.Aggregates.Staff;

namespace Healthy.Staff.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuration EF Core de l'agrégat du personnel.
/// </summary>
internal sealed class StaffConfiguration : IEntityTypeConfiguration<StaffAggregate>
{
    public void Configure(EntityTypeBuilder<StaffAggregate> builder)
    {
        builder.ToTable("Staff");

        builder.HasKey(s => s.Id);

        builder.Property(s => s.EmployeeNumber)
            .HasColumnName("EmployeeNumber")
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(s => s.FirstName)
            .HasColumnName("FirstName")
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(s => s.LastName)
            .HasColumnName("LastName")
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(s => s.StaffType)
            .HasColumnName("StaffType")
            .HasConversion<int>()
            .IsRequired();

        builder.Property(s => s.Role)
            .HasColumnName("Role")
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(s => s.Department)
            .HasColumnName("Department")
            .HasMaxLength(100)
            .IsRequired(false);

        builder.Property(s => s.SpecialtiesData)
            .HasColumnName("Specialties")
            .HasConversion(
                v => JsonSerializer.Serialize(v, (JsonSerializerOptions?)null),
                v => JsonSerializer.Deserialize<List<string>>(v) ?? new List<string>(),
                new ValueComparer<List<string>>(
                    (c1, c2) => (c1 == null ? new List<string>() : c1).SequenceEqual(c2 == null ? new List<string>() : c2),
                    c => (c == null ? new List<string>() : c).Aggregate(0, (a, v) => HashCode.Combine(a, v != null ? v.GetHashCode() : 0)),
                    c => (c == null ? new List<string>() : c).ToList()));

        builder.Property(s => s.ScheduleData)
            .HasColumnName("Schedule")
            .HasConversion(
                v => JsonSerializer.Serialize(v, (JsonSerializerOptions?)null),
                v => JsonSerializer.Deserialize<List<StaffScheduleEntry>>(v) ?? new List<StaffScheduleEntry>(),
                new ValueComparer<List<StaffScheduleEntry>>(
                    (c1, c2) => (c1 == null ? new List<StaffScheduleEntry>() : c1).SequenceEqual(c2 == null ? new List<StaffScheduleEntry>() : c2),
                    c => (c == null ? new List<StaffScheduleEntry>() : c).Aggregate(0, (a, v) => HashCode.Combine(a, v.GetHashCode())),
                    c => (c == null ? new List<StaffScheduleEntry>() : c).ToList()));

        builder.Property(s => s.Email)
            .HasColumnName("Email")
            .HasMaxLength(255)
            .IsRequired(false);

        builder.Property(s => s.PhoneNumber)
            .HasColumnName("PhoneNumber")
            .HasMaxLength(50)
            .IsRequired(false);

        builder.Property(s => s.CreatedAt)
            .HasColumnName("CreatedAt")
            .IsRequired();

        builder.Property(s => s.CreatedBy)
            .HasColumnName("CreatedBy")
            .HasMaxLength(255)
            .IsRequired(false);

        builder.Property(s => s.UpdatedAt)
            .HasColumnName("UpdatedAt")
            .IsRequired();

        builder.Property(s => s.UpdatedBy)
            .HasColumnName("UpdatedBy")
            .HasMaxLength(255)
            .IsRequired(false);

        builder.Property(s => s.DeletedAt)
            .HasColumnName("DeletedAt")
            .IsRequired(false);

        builder.HasQueryFilter(s => s.DeletedAt == null);

        builder.HasIndex(s => s.EmployeeNumber)
            .IsUnique()
            .HasDatabaseName("IX_Staff_EmployeeNumber");

        builder.HasIndex(s => s.Role)
            .HasDatabaseName("IX_Staff_Role");

        builder.HasIndex(s => s.StaffType)
            .HasDatabaseName("IX_Staff_StaffType");

        builder.HasIndex(s => s.Department)
            .HasDatabaseName("IX_Staff_Department");

        builder.HasIndex(s => new { s.LastName, s.FirstName })
            .HasDatabaseName("IX_Staff_LastName_FirstName");
    }
}
