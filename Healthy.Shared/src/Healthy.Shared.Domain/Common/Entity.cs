namespace Healthy.Shared.Domain.Common;

/// <summary>
/// Classe de base de toutes les entités de domaine.
/// </summary>
public abstract class Entity
{
    /// <summary>Obtient l'identifiant unique de l'entité.</summary>
    public Guid Id { get; protected set; }

    /// <summary>
    /// Obtient la date et l'heure (UTC) de création de l'entité.
    /// </summary>
    public DateTime CreatedAt { get; protected set; }

    /// <summary>
    /// Obtient l'identifiant de l'utilisateur qui a créé l'entité.
    /// </summary>
    public string? CreatedBy { get; protected set; }

    /// <summary>
    /// Obtient la date et l'heure (UTC) de la dernière mise à jour de l'entité.
    /// </summary>
    public DateTime UpdatedAt { get; protected set; }

    /// <summary>
    /// Obtient l'identifiant de l'utilisateur qui a mis l'entité à jour en dernier.
    /// </summary>
    public string? UpdatedBy { get; protected set; }

    /// <summary>
    /// Obtient la date et l'heure (UTC) de la suppression logique de l'entité.
    /// Vaut <see langword="null"/> si l'entité n'est pas supprimée.
    /// </summary>
    public DateTime? DeletedAt { get; protected set; }

    /// <summary>Initialise une entité avec un nouvel identifiant et des dates de création et de mise à jour à l'instant courant (UTC).</summary>
    protected Entity()
    {
        Id = Guid.NewGuid();
        CreatedAt = DateTime.UtcNow;
        UpdatedAt = DateTime.UtcNow;
    }

    /// <summary>Initialise une entité avec l'identifiant donné et des dates de création et de mise à jour à l'instant courant (UTC).</summary>
    /// <param name="id">Identifiant de l'entité.</param>
    protected Entity(Guid id)
    {
        Id = id;
        CreatedAt = DateTime.UtcNow;
        UpdatedAt = DateTime.UtcNow;
    }

    /// <summary>
    /// Renseigne les informations d'audit à la création de l'entité (dates en UTC, utilisateur de création et de mise à jour).
    /// </summary>
    public void SetCreated(string? createdBy = null)
    {
        CreatedAt = DateTime.UtcNow;
        CreatedBy = createdBy;
        UpdatedAt = DateTime.UtcNow;
        UpdatedBy = createdBy;
    }

    /// <summary>
    /// Renseigne les informations d'audit à la mise à jour de l'entité (date en UTC et utilisateur de mise à jour).
    /// </summary>
    public void SetUpdated(string? updatedBy = null)
    {
        UpdatedAt = DateTime.UtcNow;
        UpdatedBy = updatedBy;
    }

    /// <summary>
    /// Marque l'entité comme supprimée logiquement (renseigne <c>DeletedAt</c> et met à jour <c>UpdatedAt</c>).
    /// </summary>
    public void Delete()
    {
        DeletedAt = DateTime.UtcNow;
        UpdatedAt = DateTime.UtcNow;
    }

    /// <summary>
    /// Restaure une entité supprimée logiquement (efface <c>DeletedAt</c> et met à jour <c>UpdatedAt</c>).
    /// </summary>
    public void Restore()
    {
        DeletedAt = null;
        UpdatedAt = DateTime.UtcNow;
    }

    /// <summary>Deux entités sont égales lorsqu'elles ont exactement le même type et le même <c>Id</c>.</summary>
    public override bool Equals(object? obj)
    {
        if (obj is not Entity other)
            return false;

        if (ReferenceEquals(this, other))
            return true;

        if (GetType() != other.GetType())
            return false;

        return Id == other.Id;
    }

    /// <summary>Retourne le code de hachage de l'identifiant.</summary>
    public override int GetHashCode()
    {
        return Id.GetHashCode();
    }

    /// <summary>Compare deux entités selon <see cref="Equals(object?)"/> ; deux références <see langword="null"/> sont égales.</summary>
    public static bool operator ==(Entity? left, Entity? right)
    {
        if (left is null && right is null)
            return true;

        if (left is null || right is null)
            return false;

        return left.Equals(right);
    }

    /// <summary>Négation de l'opérateur d'égalité.</summary>
    public static bool operator !=(Entity? left, Entity? right)
    {
        return !(left == right);
    }
}
