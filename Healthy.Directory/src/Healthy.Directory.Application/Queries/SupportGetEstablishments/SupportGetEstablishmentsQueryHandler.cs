using Healthy.Directory.Application.Abstractions;
using Healthy.Directory.Application.DTOs;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Domain.Common;

namespace Healthy.Directory.Application.Queries.SupportGetEstablishments;

/// <summary>
/// Lit les résumés des établissements demandés par le lecteur « système » (vue <c>admin_establishment_search</c>, extension de D3). Un identifiant inconnu ou d'un
/// établissement supprimé est simplement absent (S1). Aucune entrée au journal d'audit : la consultation du compte est déjà journalisée par Staff (S2).
/// </summary>
public sealed class SupportGetEstablishmentsQueryHandler(IAdminEstablishmentSearchReader reader)
    : IQueryHandler<SupportGetEstablishmentsQuery, Result<IReadOnlyList<EstablishmentSummaryResponse>>>
{
    public async Task<Result<IReadOnlyList<EstablishmentSummaryResponse>>> HandleAsync(SupportGetEstablishmentsQuery query, CancellationToken cancellationToken)
    {
        var ids = SupportGetEstablishmentsQuery.ParseIds(query.Ids) ?? [];
        return Result.Success(await reader.GetByIdsAsync(ids, cancellationToken));
    }
}
