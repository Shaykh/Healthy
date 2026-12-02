namespace Healthy.Inventory.Application.DTOs;

/// <summary>
/// Requête d'ajustement de la quantité d'un article de stock (réapprovisionnement ou consommation).
/// </summary>
public sealed record AdjustItemQuantityRequest
{
    public decimal QuantityDelta { get; init; }
}
