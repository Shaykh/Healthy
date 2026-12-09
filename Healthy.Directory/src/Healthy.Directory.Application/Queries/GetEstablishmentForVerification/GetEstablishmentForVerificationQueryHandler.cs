using Healthy.Directory.Application.Common;
using Healthy.Directory.Application.DTOs;
using Healthy.Directory.Application.Mappings;
using Healthy.Directory.Domain;
using Healthy.Directory.Domain.Repositories;
using Healthy.Shared.Application.Cqrs;
using Healthy.Shared.Application.Establishments;
using Healthy.Shared.Domain.Common;

namespace Healthy.Directory.Application.Queries.GetEstablishmentForVerification;

/// <summary>
/// Dossier de l'établissement (établissement, sites, justificatifs connus) au titre du contexte de la cible (D3) : la vérificatrice n'a pas d'établissement
/// actif. Les justificatifs eux-mêmes (nom, lien de lecture) viennent de Compliance.
/// </summary>
public sealed class GetEstablishmentForVerificationQueryHandler(IEstablishmentRepository repository, IEstablishmentContextAccessor contextAccessor)
    : IQueryHandler<GetEstablishmentForVerificationQuery, Result<EstablishmentVerificationFileResponse>>
{
    public async Task<Result<EstablishmentVerificationFileResponse>> HandleAsync(GetEstablishmentForVerificationQuery query, CancellationToken cancellationToken)
    {
        using (contextAccessor.Use(query.EstablishmentId))
        {
            var establishment = await repository.GetAsync(query.EstablishmentId, cancellationToken);
            if (establishment is null)
                return Result.Failure<EstablishmentVerificationFileResponse>(DirectoryErrors.EstablishmentNotFound(query.EstablishmentId));

            var sites = await repository.GetSitesAsync(query.EstablishmentId, cancellationToken);
            var documents = await repository.GetDocumentsAsync(query.EstablishmentId, cancellationToken);
            var blockers = await EstablishmentScope.BlockersAsync(repository, establishment, cancellationToken);

            return Result.Success(new EstablishmentVerificationFileResponse(
                establishment.ToResponse(blockers),
                sites.Select(site => site.ToResponse()).ToList(),
                documents.Select(document => new DocumentRefResponse(document.Id, document.Kind)).ToList()));
        }
    }
}
