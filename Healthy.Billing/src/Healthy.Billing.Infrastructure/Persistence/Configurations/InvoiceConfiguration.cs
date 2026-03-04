using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using InvoiceAggregate = Healthy.Billing.Domain.Aggregates.Invoice;

namespace Healthy.Billing.Infrastructure.Persistence.Configurations;

/// <summary>
/// EF Core configuration for the Invoice aggregate.
/// </summary>
internal sealed class InvoiceConfiguration : IEntityTypeConfiguration<InvoiceAggregate>
{
    public void Configure(EntityTypeBuilder<InvoiceAggregate> builder)
    {
        builder.ToTable("Invoices");

        builder.HasKey(i => i.Id);

        builder.Property(i => i.PatientId)
            .HasColumnName("PatientId")
            .IsRequired();

        builder.Property(i => i.InvoiceNumber)
            .HasColumnName("InvoiceNumber")
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(i => i.Status)
            .HasColumnName("Status")
            .HasConversion<int>()
            .IsRequired();

        builder.Property(i => i.Amount)
            .HasColumnName("Amount")
            .HasPrecision(18, 2)
            .IsRequired();

        builder.Property(i => i.Currency)
            .HasColumnName("Currency")
            .HasMaxLength(10)
            .IsRequired();

        builder.Property(i => i.IssueDate)
            .HasColumnName("IssueDate")
            .IsRequired();

        builder.Property(i => i.DueDate)
            .HasColumnName("DueDate")
            .IsRequired(false);

        builder.Property(i => i.Description)
            .HasColumnName("Description")
            .HasMaxLength(2000)
            .IsRequired(false);

        builder.Property(i => i.AppointmentId)
            .HasColumnName("AppointmentId")
            .IsRequired(false);

        builder.Property(i => i.CreatedAt)
            .HasColumnName("CreatedAt")
            .IsRequired();

        builder.Property(i => i.CreatedBy)
            .HasColumnName("CreatedBy")
            .HasMaxLength(255)
            .IsRequired(false);

        builder.Property(i => i.UpdatedAt)
            .HasColumnName("UpdatedAt")
            .IsRequired();

        builder.Property(i => i.UpdatedBy)
            .HasColumnName("UpdatedBy")
            .HasMaxLength(255)
            .IsRequired(false);

        builder.Property(i => i.DeletedAt)
            .HasColumnName("DeletedAt")
            .IsRequired(false);

        builder.HasQueryFilter(i => i.DeletedAt == null);

        builder.HasIndex(i => i.InvoiceNumber)
            .IsUnique()
            .HasDatabaseName("IX_Invoices_InvoiceNumber");

        builder.HasIndex(i => i.PatientId)
            .HasDatabaseName("IX_Invoices_PatientId");

        builder.HasIndex(i => i.Status)
            .HasDatabaseName("IX_Invoices_Status");

        builder.HasIndex(i => new { i.AppointmentId, i.Status })
            .HasDatabaseName("IX_Invoices_AppointmentId_Status")
            .HasFilter("\"AppointmentId\" IS NOT NULL");

        // At most one draft per appointment (enforces business rule and supports idempotent handling).
        builder.HasIndex(i => i.AppointmentId)
            .IsUnique()
            .HasDatabaseName("IX_Invoices_AppointmentId_Draft_Unique")
            .HasFilter("\"AppointmentId\" IS NOT NULL AND \"Status\" = 0");
    }
}
