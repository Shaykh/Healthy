namespace Healthy.Shared.Domain.Common;

/// <summary>
/// Marqueur d'une entité rattachée à un établissement. Le filtre global EF Core (<c>ApplyEstablishmentQueryFilters</c>) et la politique RLS PostgreSQL
/// (<c>EnableEstablishmentRls</c>) la limitent à l'établissement actif ; toute entité qui expose <c>EstablishmentId</c> doit l'implémenter (règle d'architecture).
/// </summary>
public interface IEstablishmentScoped
{
    /// <summary>Identifiant de l'établissement propriétaire de la ligne (colonne <c>establishment_id</c>).</summary>
    Guid EstablishmentId { get; }
}
