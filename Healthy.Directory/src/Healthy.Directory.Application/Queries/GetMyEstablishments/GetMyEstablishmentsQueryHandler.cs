using Healthy.Directory.Application.DTOs;
using Healthy.Directory.Application.Mappings;
using Healthy.Directory.Domain.Repositories;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Domain.Common;

namespace Healthy.Directory.Application.Queries.GetMyEstablishments;

/// <summary>
/// Lit chaque établissement du claim au titre de son propre contexte d'établissement (la RLS limite chaque lecture à un établissement) ;
/// un identifiant du claim sans établissement (supprimé, pas encore créé) est ignoré.
/// </summary>
public sealed class GetMyEstablishmentsQueryHandler(
    IEstablishmentRepository repository,
    IEstablishmentContextAccessor contextAccessor) : IQueryHandler<GetMyEstablishmentsQuery, Result<IReadOnlyList<EstablishmentSummaryResponse>>>
{
    public async Task<Result<IReadOnlyList<EstablishmentSummaryResponse>>> HandleAsync(GetMyEstablishmentsQuery query, CancellationToken cancellationToken)
    {
        var summaries = new List<EstablishmentSummaryResponse>();
        foreach (var id in query.EstablishmentIds.Distinct())
        {
            using (contextAccessor.Use(id))
            {
                var establishment = await repository.GetAsync(id, cancellationToken);
                if (establishment is not null)
                    summaries.Add(establishment.ToSummary());
            }
        }

        return Result.Success<IReadOnlyList<EstablishmentSummaryResponse>>(summaries.OrderBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase).ToList());
    }
}
