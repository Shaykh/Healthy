namespace Healthy.Patient.Domain.Favorites;

/// <summary>
/// Projection locale d'une fiche de l'annuaire (D8), alimentée par <c>directory.listing-changed</c> : nom affiché et publication d'une cible. Données <b>publiques</b> seulement,
/// donc table <b>sans RLS</b> (exception comme <c>search_entries</c> de Directory). Chaque ligne garde la date de l'événement appliqué et ignore un événement plus ancien (rejeu, désordre).
/// </summary>
public sealed class DirectoryListing
{
    /// <summary>Nature de la cible (<see cref="FavoriteKinds"/>).</summary>
    public string TargetKind { get; private set; } = string.Empty;

    /// <summary>Identifiant de la cible.</summary>
    public Guid TargetId { get; private set; }

    /// <summary>Nom affiché de la fiche.</summary>
    public string DisplayName { get; private set; } = string.Empty;

    /// <summary>La fiche est visible dans l'annuaire (RG-020).</summary>
    public bool Published { get; private set; }

    /// <summary>Date de l'événement appliqué en dernier (UTC).</summary>
    public DateTime UpdatedAt { get; private set; }

    private DirectoryListing()
    {
    }

    /// <summary>Crée la ligne d'une cible connue pour la première fois.</summary>
    public static DirectoryListing Create(string kind, Guid targetId, string displayName, bool published, DateTime occurredOn) =>
        new() { TargetKind = kind, TargetId = targetId, DisplayName = displayName, Published = published, UpdatedAt = occurredOn };

    /// <summary>Applique un événement ; renvoie <see langword="false"/> (sans rien changer) s'il est plus ancien que l'état connu.</summary>
    public bool Apply(string displayName, bool published, DateTime occurredOn)
    {
        if (occurredOn < UpdatedAt)
            return false;

        DisplayName = displayName;
        Published = published;
        UpdatedAt = occurredOn;
        return true;
    }
}
