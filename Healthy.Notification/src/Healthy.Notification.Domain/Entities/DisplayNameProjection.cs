using Healthy.Shared.Domain.Common;

namespace Healthy.Notification.Domain.Entities;

/// <summary>Nom publié d'un site (<c>directory.site-changed</c>) ou d'un praticien (<c>staff.professional-profile-changed</c>) pour le texte des SMS ; l'identifiant est celui de la source.</summary>
public sealed class DisplayNameProjection : Entity
{
    /// <summary>Nature : site.</summary>
    public const string Site = "site";

    /// <summary>Nature : praticien.</summary>
    public const string Professional = "professional";

    private DisplayNameProjection()
    {
    }

    private DisplayNameProjection(Guid id) : base(id)
    {
    }

    /// <summary>Nature (<see cref="Site"/> ou <see cref="Professional"/>).</summary>
    public string Kind { get; private set; } = string.Empty;

    /// <summary>Nom affiché.</summary>
    public string Name { get; private set; } = string.Empty;

    /// <summary>Date (UTC) de l'événement qui a produit l'état courant.</summary>
    public DateTime LastEventAt { get; private set; }

    /// <summary>Crée la projection.</summary>
    public static DisplayNameProjection Create(Guid id, string kind, string name, DateTime occurredAt) => new(id) { Kind = kind, Name = name.Trim(), LastEventAt = occurredAt };

    /// <summary>Applique un nom plus récent ; un événement plus ancien est ignoré.</summary>
    public bool Apply(string name, DateTime occurredAt)
    {
        if (occurredAt < LastEventAt)
            return false;

        Name = name.Trim();
        LastEventAt = occurredAt;
        UpdatedAt = DateTime.UtcNow;
        return true;
    }
}
