using Healthy.Appointment.Domain.Booking;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Healthy.Appointment.Infrastructure.Persistence.Configurations;

/// <summary>Fiches publiées (<c>Listings</c>, D8) : données publiques, hors RLS (exception figée par <c>BookingModelAndMigrationTests</c>).</summary>
internal sealed class ListingEntryConfiguration : IEntityTypeConfiguration<ListingEntry>
{
    public void Configure(EntityTypeBuilder<ListingEntry> builder)
    {
        builder.ToTable("Listings");
        builder.HasKey(l => new { l.Kind, l.TargetId });
        builder.Property(l => l.Kind).HasMaxLength(16).IsRequired();
        builder.Property(l => l.DisplayName).HasMaxLength(300).IsRequired();
        builder.Property(l => l.LastEventAt).HasColumnType("timestamp with time zone");
    }
}

/// <summary>Consentements au traitement des données projetés : identifiants seulement, hors RLS (exception figée par <c>BookingModelAndMigrationTests</c>).</summary>
internal sealed class BookingConsentConfiguration : IEntityTypeConfiguration<BookingConsent>
{
    public void Configure(EntityTypeBuilder<BookingConsent> builder)
    {
        builder.ToTable("BookingConsents");
        builder.HasKey(c => c.ConsentId);
        builder.Property(c => c.ConsentId).ValueGeneratedNever();
        builder.HasIndex(c => c.PatientId);
    }
}

/// <summary>Champs de profil manquants projetés (noms seulement) : hors RLS (exception figée par <c>BookingModelAndMigrationTests</c>).</summary>
internal sealed class BookingProfileConfiguration : IEntityTypeConfiguration<BookingProfile>
{
    public void Configure(EntityTypeBuilder<BookingProfile> builder)
    {
        builder.ToTable("BookingProfiles");
        builder.HasKey(p => p.PatientId);
        builder.Property(p => p.PatientId).ValueGeneratedNever();
        builder.Property(p => p.LastEventAt).HasColumnType("timestamp with time zone");
    }
}

/// <summary>Inscriptions à la liste d'attente (D12) : RLS par patient ; une seule inscription active par patient et praticien.</summary>
internal sealed class WaitlistEntryConfiguration : IEntityTypeConfiguration<WaitlistEntry>
{
    public void Configure(EntityTypeBuilder<WaitlistEntry> builder)
    {
        builder.ToTable("WaitlistEntries");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.ProfessionalDisplayName).HasMaxLength(300).IsRequired();
        builder.Property(e => e.Status).HasMaxLength(16).IsRequired();
        builder.Property(e => e.WantedFrom).HasColumnType("timestamp with time zone");
        builder.Property(e => e.WantedTo).HasColumnType("timestamp with time zone");
        builder.Property(e => e.CreatedBy).HasMaxLength(255);
        builder.Property(e => e.UpdatedBy).HasMaxLength(255);
        builder.HasIndex(e => new { e.PatientId, e.ProfessionalId }).IsUnique().HasFilter("\"Status\" = 'active'");
        builder.HasIndex(e => new { e.ProfessionalId, e.Status });
    }
}

/// <summary>Offres de créneau libéré (D12) : RLS par patient, portée système pour la création et la tâche d'échéance ; une offre par inscription, créneau et libération.</summary>
internal sealed class WaitlistOfferConfiguration : IEntityTypeConfiguration<WaitlistOffer>
{
    public void Configure(EntityTypeBuilder<WaitlistOffer> builder)
    {
        builder.ToTable("WaitlistOffers");
        builder.HasKey(o => o.Id);
        builder.Property(o => o.ActLabel).HasMaxLength(200).IsRequired();
        builder.Property(o => o.SiteName).HasMaxLength(200).IsRequired();
        builder.Property(o => o.ProfessionalDisplayName).HasMaxLength(300).IsRequired();
        builder.Property(o => o.Status).HasMaxLength(16).IsRequired();
        builder.Property(o => o.Start).HasColumnType("timestamp with time zone");
        builder.Property(o => o.End).HasColumnType("timestamp with time zone");
        builder.Property(o => o.ExpiresAt).HasColumnType("timestamp with time zone");
        builder.Property(o => o.CreatedBy).HasMaxLength(255);
        builder.Property(o => o.UpdatedBy).HasMaxLength(255);
        builder.HasIndex(o => new { o.EntryId, o.SlotId, o.ReleaseId }).IsUnique();
        builder.HasIndex(o => new { o.SlotId, o.Status });
        builder.HasIndex(o => new { o.Status, o.ExpiresAt });
    }
}
