using Healthy.Patient.Domain.Favorites;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Healthy.Patient.Infrastructure.Persistence.Configurations;

/// <summary>Configuration EF Core des favoris (D8) ; table <c>favorites</c> sous RLS par <c>app.patient_id</c>, unique par (patient, nature, cible).</summary>
internal sealed class FavoriteConfiguration : IEntityTypeConfiguration<Favorite>
{
    public void Configure(EntityTypeBuilder<Favorite> builder)
    {
        builder.ToTable("favorites");
        builder.HasKey(f => f.Id);
        builder.Property(f => f.PatientId).IsRequired();
        builder.Property(f => f.TargetKind).HasMaxLength(20).IsRequired();
        builder.Property(f => f.TargetId).IsRequired();
        builder.Property(f => f.CreatedAt).IsRequired();
        builder.HasIndex(f => new { f.PatientId, f.TargetKind, f.TargetId }).IsUnique().HasDatabaseName("IX_favorites_Patient_Target");
    }
}

/// <summary>Configuration EF Core de la projection <c>directory_listings</c> (D8) : données publiques, table <b>sans RLS</b> ; clé (nature, cible).</summary>
internal sealed class DirectoryListingConfiguration : IEntityTypeConfiguration<DirectoryListing>
{
    public void Configure(EntityTypeBuilder<DirectoryListing> builder)
    {
        builder.ToTable("directory_listings");
        builder.HasKey(l => new { l.TargetKind, l.TargetId });
        builder.Property(l => l.TargetKind).HasMaxLength(20);
        builder.Property(l => l.DisplayName).HasMaxLength(300).IsRequired();
        builder.Property(l => l.Published).IsRequired();
        builder.Property(l => l.UpdatedAt).IsRequired();
    }
}
