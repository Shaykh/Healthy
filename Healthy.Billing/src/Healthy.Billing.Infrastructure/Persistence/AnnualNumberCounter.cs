namespace Healthy.Billing.Infrastructure.Persistence;

/// <summary>
/// Compteur annuel de numérotation (D21) : une ligne par année, <see cref="LastValue"/> est le dernier numéro attribué.
/// Incrémenté atomiquement en SQL (<c>INSERT ... ON CONFLICT DO UPDATE ... RETURNING</c>) par le repository.
/// </summary>
internal sealed class AnnualNumberCounter
{
    /// <summary>Année civile (clé primaire).</summary>
    public int Year { get; set; }

    /// <summary>Dernier numéro attribué pour l'année.</summary>
    public int LastValue { get; set; }
}
