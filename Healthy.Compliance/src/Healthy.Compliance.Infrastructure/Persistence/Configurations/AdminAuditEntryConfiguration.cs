using Healthy.Compliance.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Healthy.Compliance.Infrastructure.Persistence.Configurations;

/// <summary>Configuration EF Core de <c>admin_audit_log</c> (D14) : ajout seul ; la migration retire <c>UPDATE</c> et <c>DELETE</c> au rôle applicatif.</summary>
internal sealed class AdminAuditEntryConfiguration : IEntityTypeConfiguration<AdminAuditEntry>
{
    /// <summary>Index unique d'idempotence sur l'événement d'origine.</summary>
    internal const string SourceEventIndexName = "ux_admin_audit_log_source_event";

    public void Configure(EntityTypeBuilder<AdminAuditEntry> builder)
    {
        builder.ToTable("admin_audit_log");
        builder.HasKey(e => e.Id);

        builder.Property(e => e.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(e => e.ActorId).HasColumnName("actor_id").HasMaxLength(128).IsRequired();
        builder.Property(e => e.ActorRoles).HasColumnName("actor_roles").HasColumnType("text[]").IsRequired();
        builder.Property(e => e.Action).HasColumnName("action").HasMaxLength(64).IsRequired();
        builder.Property(e => e.SubjectKind).HasColumnName("subject_kind").HasMaxLength(32).IsRequired();
        builder.Property(e => e.SubjectId).HasColumnName("subject_id").HasMaxLength(256).IsRequired();
        builder.Property(e => e.Reason).HasColumnName("reason").HasMaxLength(2000);
        builder.Property(e => e.OccurredAt).HasColumnName("occurred_at").IsRequired();
        builder.Property(e => e.RecordedAt).HasColumnName("recorded_at").IsRequired();
        builder.Property(e => e.Source).HasColumnName("source").HasMaxLength(32).IsRequired();
        builder.Property(e => e.SourceEventId).HasColumnName("source_event_id");

        builder.HasIndex(e => e.SourceEventId).IsUnique().HasDatabaseName(SourceEventIndexName);
        builder.HasIndex(e => new { e.SubjectKind, e.SubjectId }).HasDatabaseName("ix_admin_audit_log_subject");
        builder.HasIndex(e => e.OccurredAt).HasDatabaseName("ix_admin_audit_log_occurred_at");
    }
}
