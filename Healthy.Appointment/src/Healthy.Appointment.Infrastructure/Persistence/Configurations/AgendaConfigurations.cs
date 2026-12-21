using System.Text.Json;
using Healthy.Appointment.Domain.Agenda;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Healthy.Appointment.Infrastructure.Persistence.Configurations;

internal sealed class AvailabilityRuleConfiguration : IEntityTypeConfiguration<AvailabilityRule>
{
    public void Configure(EntityTypeBuilder<AvailabilityRule> builder)
    {
        builder.ToTable("AvailabilityRules");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.StartTime).HasColumnType("time");
        builder.Property(r => r.EndTime).HasColumnType("time");
        builder.Property(r => r.ValidFrom).HasColumnType("date");
        builder.Property(r => r.ValidTo).HasColumnType("date");
        builder.PrimitiveCollection(r => r.ActIds).HasColumnType("uuid[]");
        builder.HasIndex(r => new { r.ProfessionalId, r.Weekday });
        builder.HasIndex(r => r.EstablishmentId);
    }
}

internal sealed class OccupiedSlotConfiguration : IEntityTypeConfiguration<OccupiedSlot>
{
    public void Configure(EntityTypeBuilder<OccupiedSlot> builder)
    {
        builder.ToTable("Slots");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.State).HasMaxLength(20).IsRequired();
        builder.Property(s => s.Reason).HasMaxLength(500);
        builder.Property(s => s.Start).HasColumnType("timestamp with time zone");
        builder.Property(s => s.End).HasColumnType("timestamp with time zone");
        builder.HasIndex(s => new { s.ProfessionalId, s.Start });
        builder.HasIndex(s => s.EstablishmentId);
        // La contrainte d'exclusion (RG-032, RG-033) est créée par la migration : EF ne sait pas exprimer EXCLUDE USING gist.
    }
}

internal sealed class AgendaActConfiguration : IEntityTypeConfiguration<AgendaAct>
{
    public void Configure(EntityTypeBuilder<AgendaAct> builder)
    {
        builder.ToTable("Acts");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Label).HasMaxLength(200).IsRequired();
        builder.HasIndex(a => a.ProfessionalId);
        builder.HasIndex(a => a.EstablishmentId);
    }
}

internal sealed class AgendaPractitionerConfiguration : IEntityTypeConfiguration<AgendaPractitioner>
{
    public void Configure(EntityTypeBuilder<AgendaPractitioner> builder)
    {
        builder.ToTable("EstablishmentPractitioners");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Status).HasMaxLength(30).IsRequired();
        builder.Property(p => p.Roles)
            .HasConversion(
                v => JsonSerializer.Serialize(v, (JsonSerializerOptions?)null),
                v => (IReadOnlyList<string>)(JsonSerializer.Deserialize<List<string>>(v, (JsonSerializerOptions?)null) ?? new List<string>()),
                new ValueComparer<IReadOnlyList<string>>(
                    (a, b) => a!.SequenceEqual(b!),
                    v => v.Aggregate(0, (hash, item) => HashCode.Combine(hash, item.GetHashCode())),
                    v => v.ToList()))
            .HasColumnType("jsonb")
            .IsRequired();
        builder.Ignore(p => p.IsActivePractitioner);
        builder.HasIndex(p => p.EstablishmentId);
        builder.HasIndex(p => p.ProfessionalId);
    }
}

internal sealed class ProfessionalStateConfiguration : IEntityTypeConfiguration<ProfessionalState>
{
    public void Configure(EntityTypeBuilder<ProfessionalState> builder)
    {
        builder.ToTable("ProfessionalStates");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.DisplayName).HasMaxLength(300);
    }
}

internal sealed class BookingSettingsConfiguration : IEntityTypeConfiguration<BookingSettings>
{
    public void Configure(EntityTypeBuilder<BookingSettings> builder)
    {
        builder.ToTable("BookingSettings");
        builder.HasKey(s => s.Id);
        builder.HasIndex(s => s.EstablishmentId).IsUnique();
    }
}

internal sealed class AgendaSiteConfiguration : IEntityTypeConfiguration<AgendaSite>
{
    public void Configure(EntityTypeBuilder<AgendaSite> builder)
    {
        builder.ToTable("Sites");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Name).HasMaxLength(200).IsRequired();
        builder.HasIndex(s => s.EstablishmentId);
    }
}

internal sealed class NextAvailabilityConfiguration : IEntityTypeConfiguration<NextAvailability>
{
    public void Configure(EntityTypeBuilder<NextAvailability> builder)
    {
        builder.ToTable("NextAvailabilities");
        builder.HasKey(n => n.Id);
        builder.Property(n => n.NextAvailableAt).HasColumnType("timestamp with time zone");
        builder.Property(n => n.PublishedAt).HasColumnType("timestamp with time zone");
        builder.HasIndex(n => new { n.ProfessionalId, n.SiteId }).IsUnique();
        builder.HasIndex(n => n.EstablishmentId);
    }
}
