using Healthy.Directory.Application.DTOs;

namespace Healthy.Directory.Application.Abstractions;

/// <summary>
/// Recherche d'établissements par nom pour l'administrateur de plateforme (RCT-12-20, extension de D3). Implémentée sous le rôle de lecture « système » de Directory,
/// réservé à la vue <c>admin_establishment_search</c> (identifiant, nom, type, statut) : la recherche traverse les établissements, ce que la RLS interdit au rôle applicatif.
/// RCT-12-21 : la même vue sert la lecture par identifiants de l'écran Support.
/// </summary>
public interface IAdminEstablishmentSearchReader
{
    /// <summary>Établissements non supprimés dont le nom contient le texte (sans tenir compte de la casse), triés par nom, dans la limite donnée.</summary>
    Task<IReadOnlyList<EstablishmentSummaryResponse>> SearchAsync(string term, int limit, CancellationToken cancellationToken = default);

    /// <summary>Établissements non supprimés dont l'identifiant est donné (RCT-12-21), triés par nom ; un identifiant inconnu ou supprimé est absent du résultat.</summary>
    Task<IReadOnlyList<EstablishmentSummaryResponse>> GetByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default);
}
