using Healthy.Inventory.Domain.Events;
using Healthy.Shared.Domain.Common;
using Healthy.Shared.Domain.Events;

namespace Healthy.Inventory.Domain.Aggregates;

/// <summary>
/// Aggregate root representing an inventory item (medical supply or equipment).
/// </summary>
public sealed class InventoryItem : AggregateRoot
{
    public string ItemCode { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public string Category { get; private set; } = string.Empty;
    public decimal Quantity { get; private set; }
    public string Unit { get; private set; } = string.Empty;
    public decimal MinimumQuantity { get; private set; }

    private InventoryItem()
    {
    }

    private InventoryItem(
        Guid id,
        string itemCode,
        string name,
        string? description,
        string category,
        decimal quantity,
        string unit,
        decimal minimumQuantity)
    {
        Id = id;
        ItemCode = itemCode;
        Name = name;
        Description = description;
        Category = category;
        Quantity = quantity;
        Unit = unit;
        MinimumQuantity = minimumQuantity;
    }

    /// <summary>
    /// Creates a new inventory item.
    /// </summary>
    public static Result<InventoryItem> Create(
        string itemCode,
        string name,
        string? description,
        string category,
        decimal quantity,
        string unit,
        decimal minimumQuantity)
    {
        if (string.IsNullOrWhiteSpace(itemCode))
            return Result.Failure<InventoryItem>(Error.Validation("Item code is required."));

        if (string.IsNullOrWhiteSpace(name))
            return Result.Failure<InventoryItem>(Error.Validation("Name is required."));

        if (string.IsNullOrWhiteSpace(category))
            return Result.Failure<InventoryItem>(Error.Validation("Category is required."));

        if (string.IsNullOrWhiteSpace(unit))
            return Result.Failure<InventoryItem>(Error.Validation("Unit is required."));

        if (quantity < 0)
            return Result.Failure<InventoryItem>(Error.Validation("Quantity cannot be negative."));

        if (minimumQuantity < 0)
            return Result.Failure<InventoryItem>(Error.Validation("Minimum quantity cannot be negative."));

        var item = new InventoryItem(
            Guid.NewGuid(),
            itemCode.Trim(),
            name.Trim(),
            description?.Trim(),
            category.Trim(),
            quantity,
            unit.Trim(),
            minimumQuantity);

        item.RaiseDomainEvent(new InventoryItemCreatedEvent(
            item.Id,
            item.ItemCode,
            item.Name,
            item.Category,
            item.Quantity,
            item.Unit));

        return Result.Success(item);
    }

    /// <summary>
    /// Updates the inventory item.
    /// </summary>
    public Result Update(
        string name,
        string? description,
        string category,
        decimal quantity,
        string unit,
        decimal minimumQuantity)
    {
        if (string.IsNullOrWhiteSpace(name))
            return Result.Failure(Error.Validation("Name is required."));

        if (string.IsNullOrWhiteSpace(category))
            return Result.Failure(Error.Validation("Category is required."));

        if (string.IsNullOrWhiteSpace(unit))
            return Result.Failure(Error.Validation("Unit is required."));

        if (quantity < 0)
            return Result.Failure(Error.Validation("Quantity cannot be negative."));

        if (minimumQuantity < 0)
            return Result.Failure(Error.Validation("Minimum quantity cannot be negative."));

        Name = name.Trim();
        Description = description?.Trim();
        Category = category.Trim();
        Quantity = quantity;
        Unit = unit.Trim();
        MinimumQuantity = minimumQuantity;

        RaiseDomainEvent(new InventoryItemUpdatedEvent(
            Id,
            ItemCode,
            Name,
            Category,
            Quantity,
            Unit));

        return Result.Success();
    }

    /// <summary>
    /// Adjusts quantity by a delta (positive for restock, negative for consumption).
    /// </summary>
    public Result AdjustQuantity(decimal delta)
    {
        var newQuantity = Quantity + delta;
        if (newQuantity < 0)
            return Result.Failure(Error.Validation("Quantity cannot become negative."));

        Quantity = newQuantity;
        return Result.Success();
    }

    /// <summary>
    /// Whether the item is below the minimum quantity (reorder threshold).
    /// </summary>
    public bool IsLowStock => Quantity <= MinimumQuantity;
}
