using Healthy.Compliance.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Healthy.Compliance.Infrastructure.Persistence.Configurations;

/// <summary>Configuration EF Core de <c>verification_documents</c> (D4).</summary>
internal sealed class VerificationDocumentConfiguration : IEntityTypeConfiguration<VerificationDocument>
{
    public void Configure(EntityTypeBuilder<VerificationDocument> builder)
    {
        builder.ToTable("verification_documents");
        builder.HasKey(d => d.Id);
        builder.Ignore(d => d.DomainEvents);

        builder.Property(d => d.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(d => d.SubjectKind).HasColumnName("subject_kind").HasMaxLength(32).IsRequired();
        builder.Property(d => d.SubjectId).HasColumnName("subject_id").IsRequired();
        builder.Property(d => d.Kind).HasColumnName("kind").HasMaxLength(64).IsRequired();
        builder.Property(d => d.FileName).HasColumnName("file_name").HasMaxLength(256).IsRequired();
        builder.Property(d => d.ContentType).HasColumnName("content_type").HasMaxLength(128).IsRequired();
        builder.Property(d => d.SizeBytes).HasColumnName("size_bytes").IsRequired();
        builder.Property(d => d.ObjectKey).HasColumnName("object_key").HasMaxLength(256).IsRequired();
        builder.Property(d => d.UploadedBy).HasColumnName("uploaded_by").HasMaxLength(128).IsRequired();
        builder.Property(d => d.UploadedAt).HasColumnName("uploaded_at").IsRequired();
        builder.Property(d => d.CreatedAt).HasColumnName("created_at").IsRequired();
        builder.Property(d => d.CreatedBy).HasColumnName("created_by").HasMaxLength(128);
        builder.Property(d => d.UpdatedAt).HasColumnName("updated_at").IsRequired();
        builder.Property(d => d.UpdatedBy).HasColumnName("updated_by").HasMaxLength(128);
        builder.Property(d => d.DeletedAt).HasColumnName("deleted_at");

        builder.HasIndex(d => new { d.SubjectId, d.UploadedAt }).HasDatabaseName("ix_verification_documents_subject");
        builder.HasIndex(d => d.ObjectKey).IsUnique().HasDatabaseName("ux_verification_documents_object_key");
    }
}
