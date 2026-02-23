using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using InventoryItemAggregate = Healthy.Inventory.Domain.Aggregates.InventoryItem;

namespace Healthy.Inventory.Infrastructure.Persistence.Configurations;

internal sealed class InventoryItemConfiguration : IEntityTypeConfiguration<InventoryItemAggregate>
{
    public void Configure(EntityTypeBuilder<InventoryItemAggregate> builder)
    {
        builder.ToTable("InventoryItems");

        builder.HasKey(i => i.Id);

        builder.Property(i => i.ItemCode)
            .HasColumnName("ItemCode")
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(i => i.Name)
            .HasColumnName("Name")
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(i => i.Description)
            .HasColumnName("Description")
            .HasMaxLength(1000)
            .IsRequired(false);

        builder.Property(i => i.Category)
            .HasColumnName("Category")
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(i => i.Quantity)
            .HasColumnName("Quantity")
            .HasPrecision(18, 4)
            .IsRequired();

        builder.Property(i => i.Unit)
            .HasColumnName("Unit")
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(i => i.MinimumQuantity)
            .HasColumnName("MinimumQuantity")
            .HasPrecision(18, 4)
            .IsRequired();

        builder.Property(i => i.CreatedAt).HasColumnName("CreatedAt").IsRequired();
        builder.Property(i => i.CreatedBy).HasColumnName("CreatedBy").HasMaxLength(255).IsRequired(false);
        builder.Property(i => i.UpdatedAt).HasColumnName("UpdatedAt").IsRequired();
        builder.Property(i => i.UpdatedBy).HasColumnName("UpdatedBy").HasMaxLength(255).IsRequired(false);
        builder.Property(i => i.DeletedAt).HasColumnName("DeletedAt").IsRequired(false);

        builder.HasQueryFilter(i => i.DeletedAt == null);

        builder.HasIndex(i => i.ItemCode)
            .IsUnique()
            .HasDatabaseName("IX_InventoryItems_ItemCode");

        builder.HasIndex(i => i.Category)
            .HasDatabaseName("IX_InventoryItems_Category");
    }
}
