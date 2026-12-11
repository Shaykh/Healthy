using Healthy.Directory.Application.Abstractions;
using Healthy.Directory.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Directory.Application.Queries.AdminSearchEstablishments;

/// <summary>
/// Recherche les établissements dont le nom contient le texte (R2) par le lecteur « système » (vue <c>admin_establishment_search</c>, extension de D3). Aucune entrée
/// au journal d'audit : une recherche n'est pas une consultation de dossier (R3). Une liste vide n'est pas une erreur.
/// </summary>
public sealed class AdminSearchEstablishmentsQueryHandler(IAdminEstablishmentSearchReader reader)
    : IQueryHandler<AdminSearchEstablishmentsQuery, Result<IReadOnlyList<EstablishmentSummaryResponse>>>
{
    /// <summary>Nombre maximal de résultats.</summary>
    public const int Limit = 20;

    public async Task<Result<IReadOnlyList<EstablishmentSummaryResponse>>> HandleAsync(AdminSearchEstablishmentsQuery query, CancellationToken cancellationToken) =>
        Result.Success(await reader.SearchAsync(query.Term.Trim().ToLowerInvariant(), Limit, cancellationToken));
}
