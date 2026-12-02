using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NotificationEntity = Healthy.Notification.Domain.Entities.Notification;

namespace Healthy.Notification.Infrastructure.Persistence.Configurations;

/// <summary>
/// Configuration EF Core de l'entité <c>Notification</c>.
/// </summary>
internal sealed class NotificationConfiguration : IEntityTypeConfiguration<NotificationEntity>
{
    public void Configure(EntityTypeBuilder<NotificationEntity> builder)
    {
        builder.ToTable("Notifications");

        builder.HasKey(n => n.Id);

        builder.Property(n => n.TargetId)
            .HasColumnName("TargetId")
            .IsRequired();

        builder.Property(n => n.TargetType)
            .HasColumnName("TargetType")
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(n => n.Title)
            .HasColumnName("Title")
            .HasMaxLength(500)
            .IsRequired();

        builder.Property(n => n.Body)
            .HasColumnName("Body")
            .HasMaxLength(4000)
            .IsRequired();

        builder.Property(n => n.Type)
            .HasColumnName("Type")
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(n => n.Source)
            .HasColumnName("Source")
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(n => n.RelatedEntityId)
            .HasColumnName("RelatedEntityId")
            .IsRequired(false);

        builder.Property(n => n.OccurredAt)
            .HasColumnName("OccurredAt")
            .IsRequired();

        builder.Property(n => n.ReadAt)
            .HasColumnName("ReadAt")
            .IsRequired(false);

        builder.Property(n => n.SourceEventId)
            .HasColumnName("SourceEventId")
            .IsRequired(false);

        builder.Property(n => n.CreatedAt)
            .HasColumnName("CreatedAt")
            .IsRequired();

        builder.Property(n => n.CreatedBy)
            .HasColumnName("CreatedBy")
            .HasMaxLength(255)
            .IsRequired(false);

        builder.Property(n => n.UpdatedAt)
            .HasColumnName("UpdatedAt")
            .IsRequired();

        builder.Property(n => n.UpdatedBy)
            .HasColumnName("UpdatedBy")
            .HasMaxLength(255)
            .IsRequired(false);

        builder.Property(n => n.DeletedAt)
            .HasColumnName("DeletedAt")
            .IsRequired(false);

        builder.HasIndex(n => n.TargetId)
            .HasDatabaseName("IX_Notifications_TargetId");

        builder.HasIndex(n => new { n.TargetId, n.OccurredAt })
            .HasDatabaseName("IX_Notifications_TargetId_OccurredAt");

        // Idempotence métier (D1, 2.5) : une seule notification par événement source, cible et type (l'historique sans SourceEventId est exclu).
        builder.HasIndex(n => new { n.SourceEventId, n.TargetId, n.Type })
            .IsUnique()
            .HasDatabaseName("IX_Notifications_SourceEventId_TargetId_Type_Unique")
            .HasFilter("\"SourceEventId\" IS NOT NULL");
    }
}
